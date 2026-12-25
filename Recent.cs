using System.IO;
using System.Text.Json;

namespace LanDrop;

/// <summary>Um arquivo que chegou (Sent falso) ou que foi para um celular. With: o nome do aparelho, ou null se veio pela pagina.</summary>
public sealed record Passed(string Path, long Size, string? With, bool Sent, DateTime When);

/// <summary>Os ultimos arquivos de cada lado. Guarda so o nome e o lugar deles, neste PC, e nunca mexe nos arquivos.</summary>
public sealed class Recent
{
    public const int Most = 30;
    readonly string _file;
    readonly Lock _gate = new();
    readonly List<Passed> _all = []; // o mais novo primeiro

    /// <summary>Chega de outras threads.</summary>
    public event Action? Changed;

    public Recent(string folder)
    {
        _file = Path.Combine(folder, "recentes.json");
        try { if (File.Exists(_file)) _all = [.. (JsonSerializer.Deserialize<List<Passed?>>(File.ReadAllText(_file)) ?? []).OfType<Passed>().Where(p => p.Path is not null)]; }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { } // estragado: comeca de novo
    }

    public List<Passed> List(bool sent) { lock (_gate) return _all.FindAll(p => p.Sent == sent); }

    /// <summary>O mesmo arquivo de novo sobe para o topo.</summary>
    public void Add(string path, long size, string? with, bool sent) => Change(() =>
    {
        _all.RemoveAll(p => p.Sent == sent && p.With == with && p.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
        _all.Insert(0, new(path, size, with, sent, DateTime.UtcNow));
        var left = Most;
        _all.RemoveAll(p => p.Sent == sent && left-- <= 0);
    });

    public void Clear(bool sent) => Change(() => _all.RemoveAll(p => p.Sent == sent));

    void Change(Action how)
    {
        lock (_gate)
        {
            how();
            try
            {
                File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(_all));
                File.Move(_file + ".tmp", _file, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vale ate fechar
        }
        Changed?.Invoke();
    }
}
