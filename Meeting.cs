using System.Buffers.Binary;
using System.Security.Cryptography;

namespace LanDrop;

/// <summary>
/// O primeiro encontro de um celular que achou este PC pela busca, sem QR code. Os dois mostram um numero de seis digitos
/// tirado do certificado e de dois sorteios; se houver alguem no meio, os numeros saem diferentes. O celular se compromete
/// com o sorteio dele antes de ver o nosso: quem estiver no meio tem uma chance em um milhao, e nao da para tentar escondido.
/// </summary>
public sealed class Meeting(byte[] print)
{
    public const int Draw = 16, Promise = 32;
    static readonly TimeSpan Hurry = TimeSpan.FromSeconds(10), Life = TimeSpan.FromMinutes(2), Quiet = TimeSpan.FromSeconds(15);

    public sealed class Guest
    {
        public string Id { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        public byte[] Number { get; } = RandomNumberGenerator.GetBytes(Draw);
        public required string Name { get; init; }
        public required string Kind { get; init; }
        public required byte[] Promise { get; init; }
        public string? Code { get; internal set; }
        internal readonly TaskCompletionSource<bool> Answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Taken;
    }

    readonly Lock _gate = new();
    Guest? _now;
    DateTime _quiet;

    /// <summary>Ha um codigo para a pessoa conferir. Chega de outra thread.</summary>
    public event Action<Guest>? Asked;
    /// <summary>Acabou; true se o celular ficou conectado.</summary>
    public event Action<Guest, bool>? Ended;

    /// <summary>Um por vez, e com uma pausa depois de cada recusa: ninguem enche a tela de pedidos.</summary>
    public Guest? Begin(string name, string kind, byte[] promise)
    {
        Guest guest;
        lock (_gate)
        {
            if (_now is not null || DateTime.UtcNow < _quiet) return null;
            _now = guest = new() { Name = name, Kind = kind, Promise = promise };
        }
        _ = Expire(guest);
        return guest;
    }

    async Task Expire(Guest guest)
    {
        await Task.Delay(Hurry);
        if (guest.Code is not null) await Task.Delay(Life);
        End(guest, false);
    }

    /// <summary>O celular revela o sorteio dele. false: nao era o prometido.</summary>
    public bool Reveal(string id, byte[] number)
    {
        Guest guest;
        lock (_gate)
        {
            if (_now is not { Code: null } g || g.Id != id) return false;
            guest = g;
            if (CryptographicOperations.FixedTimeEquals(Commit(number), g.Promise)) g.Code = CodeOf(print, number, g.Number);
        }
        if (guest.Code is null) { End(guest, false); return false; }
        Asked?.Invoke(guest);
        return true;
    }

    /// <summary>A pessoa respondeu aqui no PC.</summary>
    public void Decide(Guest guest, bool yes)
    {
        lock (_gate)
        {
            if (_now != guest) return;
            guest.Answer.TrySetResult(yes);
            if (!yes) _quiet = DateTime.UtcNow + Quiet;
        }
        if (!yes) End(guest, false);
    }

    /// <summary>Known false: recusado ou encerrado. Joined null: ainda sem resposta. Um "sim" so e entregue uma vez.</summary>
    public async Task<(bool Known, Guest? Joined)> Wait(string id, TimeSpan patience, CancellationToken stop)
    {
        Guest? guest;
        lock (_gate) guest = _now?.Id == id ? _now : null;
        if (guest?.Code is null) return (false, null);
        if (await Task.WhenAny(guest.Answer.Task, Task.Delay(patience, stop)) != guest.Answer.Task) return (true, null);
        if (!await guest.Answer.Task) return (false, null);
        lock (_gate)
        {
            if (_now != guest || guest.Taken) return (false, null);
            guest.Taken = true;
        }
        End(guest, true);
        return (true, guest);
    }

    /// <summary>O celular desistiu.</summary>
    public void Leave(string id)
    {
        Guest? guest;
        lock (_gate) guest = _now?.Id == id ? _now : null;
        if (guest is not null) End(guest, false);
    }

    void End(Guest guest, bool joined)
    {
        lock (_gate)
        {
            if (_now != guest) return;
            _now = null;
            guest.Answer.TrySetResult(false);
        }
        if (guest.Code is not null) Ended?.Invoke(guest, joined);
    }

    // O mesmo calculo esta em Meet.java.
    public static byte[] Commit(byte[] number) => SHA256.HashData([.. "landrop-compromisso"u8, .. number]);

    public static string CodeOf(byte[] print, byte[] phone, byte[] pc) =>
        (BinaryPrimitives.ReadUInt32BigEndian(SHA256.HashData([.. "landrop-codigo"u8, .. print, .. phone, .. pc])) % 1_000_000).ToString("D6");
}
