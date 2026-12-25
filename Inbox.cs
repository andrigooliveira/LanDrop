using System.IO;
using System.Runtime.InteropServices;

namespace LanDrop;

/// <summary>A pasta onde tudo chega.</summary>
public sealed class Inbox(string usual)
{
    static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(0, 10).SelectMany(i => new[] { "COM" + i, "LPT" + i })];
    readonly Lock _gate = new();

    /// <summary>A escolhida nos Ajustes ou, sem escolha, a de costume.</summary>
    public string Folder => Settings.Current.Folder is { Length: > 0 } f ? f : usual;

    public static string Default()
    {
        SHGetKnownFolderPath(new("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out var downloads);
        return Path.Combine(downloads, "LanDrop");
    }

    /// <summary>O nome vem de fora: sobra so um nome de arquivo valido, nunca um caminho.</summary>
    public static string Clean(string name)
    {
        name = name.Replace('\\', '/').Split('/')[^1];
        name = string.Concat(name.Select(c => char.IsControl(c) || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.', ' ');
        var (stem, ext) = (Path.GetFileNameWithoutExtension(name), Path.GetExtension(name));
        if (ext.Length > 20) (stem, ext) = (name, "");
        if (stem.Length > 120) stem = stem[..120];
        if (stem.Length == 0) stem = "arquivo";
        if (Reserved.Contains(stem.Split('.')[0].Trim(), StringComparer.OrdinalIgnoreCase)) stem = "_" + stem;
        return stem + ext;
    }

    /// <summary>Grava em um arquivo provisorio e so da o nome final quando chegou inteiro.</summary>
    public async Task<string> Save(string name, Stream from, long size, Action<double> progress, CancellationToken stop)
    {
        var folder = Folder;
        Directory.CreateDirectory(folder);
        var part = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".parte");
        try
        {
            await using (var to = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 17, true))
            {
                var buffer = new byte[1 << 17];
                var (total, shown) = (0L, 0.0);
                for (int n; (n = await from.ReadAsync(buffer, stop)) > 0;)
                {
                    await to.WriteAsync(buffer.AsMemory(0, n), stop);
                    total += n;
                    var p = size > 0 ? (double)total / size : 0;
                    if (p - shown >= 0.01) progress(shown = p);
                }
                if (total != size) throw new IOException("O arquivo chegou incompleto.");
            }
            lock (_gate)
            {
                var path = Free(folder, Clean(name));
                File.Move(part, path);
                return path;
            }
        }
        catch
        {
            try { File.Delete(part); } catch (IOException) { }
            throw;
        }
    }

    static string Free(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        for (var i = 2; File.Exists(path) || Directory.Exists(path); i++)
            path = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(name)} ({i}){Path.GetExtension(name)}");
        return path;
    }

    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, nint token, out string path);
}
