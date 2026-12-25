using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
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

/// <summary>Servidor na rede local. Sem a chave do QR code, so entrega a pagina vazia.</summary>
public sealed class Server(Inbox inbox, Pairing pairing, IArrivals arrivals, int port, bool onlyHere)
{
    const long MaxFile = 20L << 30;
    const int MaxText = 200_000;

    public string Link => $"http://{(onlyHere ? "127.0.0.1" : Address())}:{port}/#{pairing.Key}";
    public string Place => $"{(onlyHere ? "127.0.0.1" : Address())}:{port}";

    public async Task Start(Action<WebApplication>? extra = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Limits.MaxRequestBodySize = MaxFile;
            k.Listen(onlyHere ? IPAddress.Loopback : IPAddress.Any, port);
        });
        var app = builder.Build();

        using var file = typeof(Server).Assembly.GetManifestResourceStream("celular.html")!;
        var page = new StreamReader(file).ReadToEnd();
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "landrop.apk"))) page = page.Replace("data-apk=\"\"", "data-apk=\"1\"");

        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h.CacheControl = "no-store";
            h.XContentTypeOptions = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src blob: data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            if (ctx.Request.Path.StartsWithSegments("/api") && !pairing.Matches(ctx.Request.Headers["X-Chave"].ToString()))
            {
                ctx.Response.StatusCode = 401;
                return;
            }
            h["X-Cor"] = Theme.Strong(); // o app do celular usa a mesma cor
            await next();
        });

        app.MapGet("/", () => Results.Content(page.Replace("#0a6fe0", Theme.Strong()), "text/html; charset=utf-8"));
        var apk = Path.Combine(AppContext.BaseDirectory, "landrop.apk");
        app.MapGet("/landrop.apk", () => File.Exists(apk) ? Results.File(apk, "application/vnd.android.package-archive", "landrop.apk") : Results.NotFound());
        app.MapGet("/api/ola", () => { arrivals.Hello(); return Results.Text(Environment.MachineName); });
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
                item.Done(await inbox.Save(name, ctx.Request.Body, size, item.Progress, ctx.RequestAborted));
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

    public bool Matches(string given) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(Key));
}
