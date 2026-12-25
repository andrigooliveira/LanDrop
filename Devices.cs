using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LanDrop;

/// <summary>Um celular ou tablet com o app conectado.</summary>
public sealed record Device(string Id, string Name, string Kind, DateTime Seen);

/// <summary>
/// Os aparelhos conhecidos. Cada um tem a propria chave, tirada da chave do QR code e do numero dele: remover um da lista
/// o desconecta sem mexer nos outros. Trocar o codigo desconecta todos.
/// </summary>
public sealed class Devices
{
    const int Most = 50;
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(1);
    readonly string _file;
    readonly Pairing _pairing;
    readonly Lock _gate = new();
    List<Device> _all = [];

    /// <summary>Chega de outras threads.</summary>
    public event Action? Changed;

    public Devices(string folder, Pairing pairing)
    {
        (_file, _pairing) = (Path.Combine(folder, "aparelhos.json"), pairing);
        try { if (File.Exists(_file)) _all = JsonSerializer.Deserialize<List<Device>>(File.ReadAllText(_file)) ?? []; }
        catch (JsonException) { } // estragado: os aparelhos se conectam de novo
        pairing.Renewed += () => Change(all => all.Clear());
    }

    public List<Device> All { get { lock (_gate) return [.. _all.OrderByDescending(d => d.Seen)]; } }

    /// <summary>Devolve o numero e a chave do aparelho novo.</summary>
    public (string Id, string Key) Add(string name, string kind)
    {
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        Change(all =>
        {
            if (all.Count >= Most) all.Remove(all.MinBy(d => d.Seen)!);
            all.Add(new(id, Clean(name), kind == "tablet" ? "tablet" : "celular", DateTime.UtcNow));
        });
        return (id, KeyOf(id)!);
    }

    public void Remove(string id) => Change(all => all.RemoveAll(d => d.Id == id));

    /// <summary>null: nao e daqui ou foi removido.</summary>
    public string? KeyOf(string id)
    {
        lock (_gate) if (!_all.Any(d => d.Id == id)) return null;
        return Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_pairing.Key), Encoding.UTF8.GetBytes("landrop-aparelho" + id)))[..32];
    }

    public bool Matches(string id, string given) => KeyOf(id) is { } key && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(key));

    public void Touch(string id)
    {
        lock (_gate) if (_all.Find(d => d.Id == id) is not { } old || DateTime.UtcNow - old.Seen < Fresh) return;
        Change(all => { var i = all.FindIndex(d => d.Id == id); if (i >= 0) all[i] = all[i] with { Seen = DateTime.UtcNow }; });
    }

    void Change(Action<List<Device>> how)
    {
        lock (_gate)
        {
            how(_all);
            try
            {
                File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(_all));
                File.Move(_file + ".tmp", _file, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vale ate fechar
        }
        Changed?.Invoke();
    }

    /// <summary>O nome vem de fora e aparece na tela: sem quebras, sem letras invisiveis, curto.</summary>
    public static string Clean(string name)
    {
        var s = string.Concat(name.EnumerateRunes().Where(r => Rune.GetUnicodeCategory(r) is not (System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format
            or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator)).Take(40).Select(r => r.ToString())).Trim();
        return s.Length == 0 ? Tr("Celular") : s;
    }

    /// <summary>O tipo deste PC, para o icone no celular.</summary>
    public static string Here { get; } = PowerDeterminePlatformRole() is 2 or 8 ? "notebook" : "mesa"; // movel ou prancheta

    [DllImport("powrprof")] static extern int PowerDeterminePlatformRole();
}
