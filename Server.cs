using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace LanDrop;

/// <summary>O que a interface precisa saber. Chega de outras threads.</summary>
public interface IArrivals
{
    void Hello();
    IArrival Begin(string name, long size);
    void Text(string text);
}

public interface IArrival
{
    void Progress(double part);
    void Done(string path);
    void Failed();
}

/// <summary>
/// Servidor na rede local, em duas portas: a pagina do navegador em http e o app do celular em TLS. Sem a chave do QR
/// code, so entrega a pagina vazia.
/// </summary>
public sealed class Server(Inbox inbox, Pairing pairing, Devices devices, Outbox outbox, Recent recent, X509Certificate2 identity, IArrivals arrivals, int port, bool onlyHere)
{
    const long MaxFile = 20L << 30;
    const int MaxText = 200_000;
    readonly int _securePort = port + 10;
    readonly byte[] _print = identity.GetCertHash(HashAlgorithmName.SHA256);

    /// <summary>O encontro com quem achou este PC pela busca.</summary>
    public Meeting Meeting { get; } = new(identity.GetCertHash(HashAlgorithmName.SHA256));

    public string Link => $"http://{(onlyHere ? "127.0.0.1" : Address())}:{port}/#{pairing.Key}";
    public string Place => $"{(onlyHere ? "127.0.0.1" : Address())}:{port}";

    /// <summary>As traducoes que a pagina usa, para ela escolher pela lingua do navegador.</summary>
    static string PageTexts(string page)
    {
        var lines = Lang.Lines().Where(c => page.Contains(c[0])).ToList();
        return JsonSerializer.Serialize(Lang.All.Select((l, i) => (l.Code, i)).Skip(1).ToDictionary(l => l.Code, l => lines.ToDictionary(c => c[0], c => c[l.i])));
    }

    public async Task Start(Action<WebApplication>? extra = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelHttpsConfiguration();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Limits.MaxRequestBodySize = MaxFile;
            var at = onlyHere ? IPAddress.Loopback : IPAddress.Any;
            k.Listen(at, port);
            k.Listen(at, _securePort, o => o.UseHttps(identity, t => t.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13));
        });
        var app = builder.Build();

        using var file = typeof(Server).Assembly.GetManifestResourceStream("celular.html")!;
        var page = new StreamReader(file).ReadToEnd();
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "landrop.apk"))) page = page.Replace("data-apk=\"\"", "data-apk=\"1\"").Replace("/landrop.apk", "/landrop.apk?v=" + Updater.AppCode);

        page = page.Replace("/*textos*/{}", PageTexts(page));

        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h.CacheControl = "no-store";
            h.XContentTypeOptions = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src blob: data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            var (who, given) = (ctx.Request.Headers["X-Aparelho"].ToString(), ctx.Request.Headers["X-Chave"].ToString());
            if (ctx.Request.Path.StartsWithSegments("/api") && !(who.Length == 0 ? pairing.Matches(given, ctx.Request.IsHttps) : ctx.Request.IsHttps && devices.Matches(who, given)))
            {
                ctx.Response.StatusCode = 401;
                return;
            }
            if (who.Length > 0 && ctx.Request.Path.StartsWithSegments("/api")) devices.Touch(who);
            h["X-Tipo"] = Devices.Here;
            h["X-Cor"] = Theme.Strong(); // o app do celular usa a mesma cor
            if (Updater.AppCode > 0) h["X-App"] = Updater.AppCode.ToString(); // o app do celular ve se ha um mais novo aqui
            await next();
        });

        app.MapGet("/", () => Results.Content(page.Replace("#0a6fe0", Theme.Strong()), "text/html; charset=utf-8"));
        var apk = Path.Combine(AppContext.BaseDirectory, "landrop.apk");
        // O numero no endereco e no nome: o navegador guardava o arquivo antigo e o entregava no lugar do novo.
        app.MapGet("/landrop.apk", (string? v) => !File.Exists(apk) ? Results.NotFound() : v != Updater.AppCode.ToString() ? Results.Redirect("/landrop.apk?v=" + Updater.AppCode)
            : Results.File(apk, "application/vnd.android.package-archive", $"landrop-{Updater.Current}.apk"));
        // A busca do app chega aqui. Escondido nos Ajustes, so diz que e um LanDrop: quem ja esta conectado ainda precisa achar este PC.
        app.MapGet("/quem", () => Results.Text(Settings.Current.Discoverable
            ? $"LanDrop\n{_securePort}\n{Convert.ToHexStringLower(_print.AsSpan(0, 8))}\n{Devices.Here}\n{Environment.MachineName}" : "LanDrop"));
        app.MapGet("/prova/{nonce}/{who}", (string nonce, string who) => devices.KeyOf(who) is not { } key ? Results.NotFound()
            : nonce.Length == 32 && nonce.All(char.IsAsciiHexDigit) ? Results.Bytes(Proof(key, Convert.FromHexString(nonce), _securePort, _print)) : Results.BadRequest());
        app.MapGet("/prova/{nonce}", (string nonce) => nonce.Length == 32 && nonce.All(char.IsAsciiHexDigit)
            ? Results.Bytes(Proof(pairing.Key, Convert.FromHexString(nonce), _securePort, _print)) : Results.BadRequest());
        app.MapGet("/api/ola", () => { arrivals.Hello(); return Results.Text(Environment.MachineName); });
        // Quem leu o QR code troca a chave geral por uma so sua e entra na lista.
        app.MapPost("/api/aparelho", async (HttpContext ctx) =>
        {
            if (!ctx.Request.IsHttps || ctx.Request.Headers.ContainsKey("X-Aparelho") || await Small(ctx) is not { } said) return Results.BadRequest();
            var (kind, name) = Introduced(said);
            var (id, key) = devices.Add(name, kind);
            return Results.Text(id + "\n" + key);
        });
        // Do PC para o celular (Outbox.cs): o app pergunta, baixa e diz se guardou.
        app.MapGet("/api/saida", async (HttpContext ctx) =>
        {
            if (ctx.Request.Headers["X-Aparelho"].ToString() is not { Length: > 0 } who) return Results.BadRequest();
            var mine = await outbox.Wait(who, TimeSpan.FromSeconds(20), ctx.RequestAborted);
            return mine.Count == 0 ? Results.NoContent() : Results.Text(string.Join('\n', mine.Take(100).Select(p => p.Id + " " + p.Name)));
        });
        app.MapGet("/api/saida/{id}", async (HttpContext ctx, string id) =>
        {
            Stream Start(long size) { ctx.Response.ContentLength = size; ctx.Response.ContentType = "application/octet-stream"; return ctx.Response.Body; }
            try { if (!await outbox.Send(ctx.Request.Headers["X-Aparelho"].ToString(), id, Start, ctx.RequestAborted)) ctx.Response.StatusCode = 410; }
            catch (Exception e) when (e is OperationCanceledException or IOException) { ctx.Abort(); } // caiu, ou a pessoa cancelou
        });
        app.MapPost("/api/saida/{id}/{end}", (HttpContext ctx, string id, string end) => { outbox.Finish(ctx.Request.Headers["X-Aparelho"].ToString(), id, end == "ok"); return Results.Ok(); });
        app.MapPost("/api/sair", (HttpContext ctx) => { devices.Remove(ctx.Request.Headers["X-Aparelho"].ToString()); return Results.Ok(); });

        // O encontro sem QR code (Meeting.cs). So pela ligacao cifrada.
        app.MapPost("/encontro", async (HttpContext ctx) =>
        {
            if (!ctx.Request.IsHttps || !Settings.Current.Discoverable) return Results.StatusCode(403);
            if (await Small(ctx) is not { Length: > Meeting.Promise } said) return Results.BadRequest();
            var (kind, name) = Introduced(said[Meeting.Promise..]);
            return Meeting.Begin(Devices.Clean(name), kind, said[..Meeting.Promise]) is { } g ? Results.Bytes([.. Encoding.ASCII.GetBytes(g.Id), .. g.Number]) : Results.StatusCode(409);
        });
        app.MapPost("/encontro/{id}", async (HttpContext ctx, string id) =>
            ctx.Request.IsHttps && await Small(ctx) is { Length: Meeting.Draw } number && Meeting.Reveal(id, number) ? Results.Ok() : Results.BadRequest());
        app.MapGet("/encontro/{id}", async (HttpContext ctx, string id) =>
        {
            if (!ctx.Request.IsHttps) return Results.StatusCode(403);
            var (known, joined) = await Meeting.Wait(id, TimeSpan.FromSeconds(20), ctx.RequestAborted);
            if (!known) return Results.StatusCode(403);
            if (joined is null) return Results.NoContent();
            var (mine, key) = devices.Add(joined.Name, joined.Kind);
            return Results.Text(mine + "\n" + key);
        });
        app.MapPost("/encontro/{id}/sair", (HttpContext ctx, string id) => { if (ctx.Request.IsHttps) Meeting.Leave(id); return Results.Ok(); });

        app.MapPost("/api/texto", async (HttpContext ctx) =>
        {
            if (ctx.Request.ContentLength is not (> 0 and <= MaxText)) return Results.StatusCode(413);
            var text = (await new StreamReader(ctx.Request.Body, Encoding.UTF8).ReadToEndAsync()).Trim();
            if (text.Length == 0) return Results.BadRequest();
            arrivals.Text(text);
            return Results.Ok();
        });
        app.MapPost("/api/arquivo", async (HttpContext ctx) =>
        {
            if (ctx.Request.ContentLength is not { } size) return Results.StatusCode(411);
            string name;
            try { name = Uri.UnescapeDataString(ctx.Request.Headers["X-Nome"].ToString()); }
            catch (UriFormatException) { name = ""; }
            name = Inbox.Clean(name);
            try
            {
                Directory.CreateDirectory(inbox.Folder);
                // Pasta de rede nao tem letra: ali o espaco so aparece ao gravar.
                if (Path.GetPathRoot(Path.GetFullPath(inbox.Folder)) is { } root && !root.StartsWith(@"\\") && new DriveInfo(root).AvailableFreeSpace < size + (100 << 20)) return Results.StatusCode(507);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Results.StatusCode(500); } // pendrive tirado, por exemplo
            var item = arrivals.Begin(name, size);
            try
            {
                var path = await inbox.Save(name, ctx.Request.Body, size, item.Progress, ctx.RequestAborted);
                item.Done(path);
                recent.Add(path, size, devices.All.Find(d => d.Id == ctx.Request.Headers["X-Aparelho"].ToString())?.Name, sent: false);
                return Results.Ok();
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or UnauthorizedAccessException)
            {
                item.Failed();
                return Results.StatusCode(500);
            }
        });
        extra?.Invoke(app);
        await app.StartAsync();
    }

    static async Task<byte[]?> Small(HttpContext ctx)
    {
        if (ctx.Request.ContentLength is not { } size || size is <= 0 or > 512) return null;
        var b = new byte[size];
        await ctx.Request.Body.ReadExactlyAsync(b, ctx.RequestAborted);
        return b;
    }

    /// <summary>"tipo", quebra de linha e nome.</summary>
    static (string Kind, string Name) Introduced(byte[] said) => Encoding.UTF8.GetString(said).Split('\n', 2) is [var kind, var name] ? (kind, name) : ("celular", "");

    /// <summary>
    /// Porta segura (2), impressao do certificado (32) e a prova (32) de que quem responde conhece a chave. Com ela o app
    /// sabe que fala com este PC e nao com alguem no meio do caminho.
    /// </summary>
    public static byte[] Proof(string key, byte[] nonce, int port, byte[] print)
    {
        byte[] said = [(byte)(port >> 8), (byte)port, .. print];
        byte[] proven = [.. "landrop-certificado"u8, .. nonce, .. said];
        return [.. said, .. HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), proven)];
    }

    /// <summary>O endereco da placa que sai para a rede. Placas virtuais quase nunca tem gateway.</summary>
    static string Address() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
            .ThenByDescending(n => n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "127.0.0.1";
}

/// <summary>A chave que so quem leu o QR code tem.</summary>
public sealed class Pairing
{
    readonly string _file;
    public string Key { get; private set; }

    public Pairing(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "chave.txt");
        Key = File.Exists(_file) ? File.ReadAllText(_file).Trim() : "";
        First = Key.Length != 32;
        if (First) Renew();
    }

    public bool First { get; }

    public event Action? Renewed;

    public void Renew()
    {
        File.WriteAllText(_file, Key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)));
        Renewed?.Invoke();
    }

    /// <summary>
    /// A chave em si so vale pela ligacao cifrada. A pagina, que e aberta, manda um codigo derivado dela: quem o capturar
    /// na rede nao chega a chave nem consegue abrir o que o app envia.
    /// </summary>
    public bool Matches(string given, bool secure) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(secure ? Key : PageCode(Key)));

    public static string PageCode(string key) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), "landrop-pagina"u8));
}
