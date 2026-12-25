using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LanDrop;

/// <param name="Hash">SHA-256 do pacote, calculado e assinado ao publicar.</param>
public record Release(Version Version, string Notes, Uri File, string Hash);

/// <summary>
/// Procura versao nova nas releases do GitHub e troca os arquivos do app. A versao e o hash vem assinados com uma chave
/// que nao fica no GitHub: quem invadisse a conta de la ainda nao conseguiria empurrar um programa.
/// </summary>
public static class Updater
{
    const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAETKYM6o0gc1l67lOO04Dy6uj/mXeMYM+Jcdi0VV10lyVQPjMWs1rKOnmRFYGRtXXlVr5pbPxZwiYbI4GUKX5grg==";
    const string OldPrefix = ".antiga-", NewPrefix = ".nova-";
    const long MaxSize = 200_000_000;

    static readonly string Folder = AppContext.BaseDirectory;
    static readonly HttpClient Http = CreateClient();
    static string _source = "https://github.com/andrigooliveira/LanDrop/releases/";
    static string[] _args = [];

    public static Version Current { get; } = Short(Assembly.GetExecutingAssembly().GetName().Version!);
    /// <summary>A versao do app de Android que vem junto, no formato dele: 0.2.1 e 201.</summary>
    public static int AppCode { get; } = File.Exists(Path.Combine(Folder, "landrop.apk")) ? Current.Major * 10000 + Current.Minor * 100 + Current.Build : 0;
    public static Release? Available { get; private set; }
    public static bool Installing { get; private set; }

    /// <summary>Achou uma versao nova. Chega na thread da tela.</summary>
    public static event Action? Found;

    static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("LanDrop");
        return http;
    }

    static Version Short(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>Procura agora ha pouco e a cada seis horas. idle: nao ha envio nem janela aberta para interromper.</summary>
    /// <param name="source">So no modo de teste: de onde baixar no lugar do GitHub.</param>
    public static void Start(string[] args, Func<bool> idle, string? source)
    {
        _args = args;
        if (source is not null) _source = source;
        CleanUp();
        var last = DateTime.MinValue;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(source is null ? 30 : 1) };
        timer.Tick += async (_, _) =>
        {
            timer.Interval = TimeSpan.FromSeconds(source is null ? 300 : 1);
            if (!Settings.Current.AutoUpdate || Installing) return;
            try
            {
                if (Available is null && DateTime.UtcNow - last > TimeSpan.FromHours(6)) { last = DateTime.UtcNow; await Check(); }
                if (Available is { } release && idle() && await Install(release)) Restart();
            }
            catch (Exception e) when (IsExpected(e)) { Available = null; } // tenta de novo na proxima busca
        };
        timer.Start();
    }

    /// <summary>null se ja estiver na ultima. Chamar da thread da tela.</summary>
    public static async Task<Release?> Check()
    {
        using var reply = await Http.GetAsync($"{_source}latest/download/versao.json?{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"); // o GitHub repete a mesma resposta por minutos
        if (reply.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // versao publicada sem atualizador
        reply.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        var release = Read(json.RootElement);
        Available = release.Version > Current ? release : null;
        if (Available is not null) Found?.Invoke();
        return Available;
    }

    static Release Read(JsonElement json)
    {
        string Text(string name) => json.GetProperty(name).GetString() ?? "";
        var (version, hash) = (Text("versao"), Text("sha256"));
        if (!Version.TryParse(version, out var v) || !Signed(PublicKey, version, hash, Text("assinatura"))) throw new InvalidDataException(Tr("A atualização publicada não tem a assinatura certa."));
        v = Short(v);
        return new(v, Text("notas"), new($"{_source}download/v{v}/LanDrop.zip"), hash);
    }

    public static bool Signed(string publicKey, string version, string hash, string signature)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.VerifyData(Encoding.UTF8.GetBytes($"LanDrop|{version}|{hash}"), Convert.FromBase64String(signature), HashAlgorithmName.SHA256);
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return false; }
    }

    /// <summary>Baixa, confere e troca os arquivos. O app aberto segue na versao antiga ate reiniciar. false se ja havia uma instalacao em andamento.</summary>
    public static async Task<bool> Install(Release release, Action<double>? progress = null)
    {
        if (Installing) return false;
        Installing = true;
        var staging = Path.Combine(Folder, NewPrefix + DateTime.Now.Ticks);
        try
        {
            using var zip = await Download(release, progress);
            await Task.Run(() =>
            {
                if (!Convert.ToHexString(SHA256.HashData(zip)).Equals(release.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Tr("O arquivo baixado não confere com o publicado."));
                zip.Position = 0;
                Directory.CreateDirectory(staging);
                using var package = new ZipArchive(zip);
                package.ExtractToDirectory(staging);
                if (!File.Exists(Path.Combine(staging, "LanDrop.exe"))) throw new InvalidDataException(Tr("O pacote veio incompleto."));
                // So o que veio no pacote: o antivirus pode por arquivos dele ali enquanto examina.
                Swap(staging, package.Entries.Where(e => e.Name != "").Select(e => e.FullName));
                TellWindows(release.Version);
            });
            return true;
        }
        finally
        {
            Installing = false;
            Remove(staging);
        }
    }

    static async Task<MemoryStream> Download(Release release, Action<double>? progress)
    {
        using var reply = await Http.GetAsync(release.File, HttpCompletionOption.ResponseHeadersRead);
        reply.EnsureSuccessStatusCode();
        var total = reply.Content.Headers.ContentLength ?? 0;
        await using var source = await reply.Content.ReadAsStreamAsync();
        var file = new MemoryStream();
        var buffer = new byte[81920];
        while (await source.ReadAsync(buffer) is var read and > 0)
        {
            file.Write(buffer, 0, read);
            if (file.Length > MaxSize) throw new InvalidDataException(Tr("O arquivo é grande demais."));
            if (total > 0) progress?.Invoke((double)file.Length / total);
        }
        file.Position = 0;
        return file;
    }

    /// <summary>O Windows nao deixa apagar um programa aberto, mas deixa mudar de lugar. Se algo falhar, volta tudo.</summary>
    static void Swap(string staging, IEnumerable<string> names)
    {
        var old = Path.Combine(Folder, OldPrefix + DateTime.Now.Ticks);
        var done = new Stack<(string Target, string? Saved)>();
        try
        {
            foreach (var name in names)
            {
                string file = Path.Combine(staging, name), target = Path.Combine(Folder, name), saved = Path.Combine(old, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                var existed = File.Exists(target);
                if (existed) Move(target, saved);
                done.Push((target, existed ? saved : null));
                Move(file, target);
            }
        }
        catch
        {
            foreach (var (target, saved) in done)
            {
                if (File.Exists(target)) File.Delete(target);
                if (saved is not null) File.Move(saved, target);
            }
            throw;
        }
    }

    /// <summary>Um arquivo novo pode ficar preso por instantes, enquanto o antivirus o examina.</summary>
    static void Move(string from, string to)
    {
        for (var i = 0; ; i++)
        {
            try { File.Move(from, to); return; }
            catch (Exception e) when (i < 20 && e is (IOException or UnauthorizedAccessException)) { Thread.Sleep(250); }
        }
    }

    /// <summary>Quem usou o instalador aparece em Aplicativos instalados: la tambem muda a versao.</summary>
    static void TellWindows(Version version)
    {
        try
        {
            using var entry = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\LanDrop", true);
            if (entry?.GetValue("InstallLocation") is string folder && Path.TrimEndingDirectorySeparator(folder).Equals(Path.TrimEndingDirectorySeparator(Folder), StringComparison.OrdinalIgnoreCase))
                entry.SetValue("DisplayVersion", version.ToString());
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException) { } // so um rotulo
    }

    /// <summary>Apaga o que sobrou da versao anterior.</summary>
    static void CleanUp()
    {
        foreach (var prefix in new[] { OldPrefix, NewPrefix })
            foreach (var folder in Directory.GetDirectories(Folder, prefix + "*")) Remove(folder);
    }

    static void Remove(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // ainda em uso: fica para a proxima
    }

    /// <summary>A copia nova espera esta sair, para as duas nao disputarem a porta.</summary>
    public static void Restart(params string[] more)
    {
        var start = new ProcessStartInfo(Path.Combine(Folder, "LanDrop.exe")) { UseShellExecute = false };
        foreach (var a in _args.Concat(more)) start.ArgumentList.Add(a);
        start.ArgumentList.Add("--depois-de");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        using (Process.Start(start)) { }
        Application.Current.Shutdown();
    }

    public static bool IsExpected(Exception e) =>
        e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidDataException or JsonException or KeyNotFoundException;
}
