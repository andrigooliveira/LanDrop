using System.IO;
using System.Security.Cryptography;

namespace LanDrop;

public enum ParcelState { Waiting, Sending, Done, Failed }

/// <summary>Um arquivo daqui para um celular.</summary>
public sealed class Parcel(string device, string path)
{
    public string Id { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
    public string Device => device;
    public string Path => path;
    public string Name { get; } = System.IO.Path.GetFileName(path);
    public ParcelState State { get; internal set; }
    public double Part { get; internal set; }
    internal bool Gone; // saiu inteiro daqui; falta o celular confirmar
}

/// <summary>
/// O que espera para ir do PC ao celular. O PC nunca chama o celular: o app, enquanto esta aberto, pergunta o que ha para ele.
/// So sai daqui o que a pessoa escolheu, e so para o aparelho escolhido. Vale ate fechar o LanDrop.
/// </summary>
public sealed class Outbox
{
    readonly Lock _gate = new();
    readonly List<Parcel> _all = [];
    readonly Dictionary<string, int> _here = []; // perguntas em aberto de cada aparelho
    TaskCompletionSource _bell = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Chega de outras threads.</summary>
    public event Action? Changed;

    /// <summary>O celular guardou um arquivo. Chega de outras threads.</summary>
    public event Action<Parcel>? Arrived;

    public List<Parcel> All { get { lock (_gate) return [.. _all]; } }
    public bool Busy { get { lock (_gate) return _all.Any(p => p.State is ParcelState.Waiting or ParcelState.Sending); } }

    /// <summary>O app esta aberto nesse aparelho agora.</summary>
    public bool Listening(string device) { lock (_gate) return _here.GetValueOrDefault(device) > 0 || _all.Any(p => p.Device == device && p.State == ParcelState.Sending); }

    public void Add(string device, IEnumerable<string> files)
    {
        lock (_gate) _all.AddRange(files.Select(f => new Parcel(device, f)));
        Ring();
    }

    /// <summary>Tira da lista. Um envio no meio do caminho para.</summary>
    public void Remove(string id) { lock (_gate) _all.RemoveAll(p => p.Id == id); Ring(); }

    public void Forget(Func<string, bool> known) { lock (_gate) if (_all.RemoveAll(p => !known(p.Device)) == 0) return; Ring(); }

    /// <summary>O que ha para este aparelho; se nada, espera um pouco.</summary>
    public async Task<List<Parcel>> Wait(string device, TimeSpan patience, CancellationToken stop)
    {
        lock (_gate) _here[device] = _here.GetValueOrDefault(device) + 1;
        Changed?.Invoke();
        try
        {
            // O app pede uma coisa por vez: se ele pergunta de novo sem ter confirmado, nao guardou.
            lock (_gate) foreach (var p in _all) if (p.Device == device && p is { State: ParcelState.Sending, Gone: true }) (p.State, p.Part, p.Gone) = (ParcelState.Waiting, 0, false);
            var late = Task.Delay(patience, stop);
            while (true)
            {
                Task bell;
                lock (_gate)
                {
                    if (_all.FindAll(p => p.Device == device && p.State == ParcelState.Waiting) is { Count: > 0 } mine) return mine;
                    bell = _bell.Task;
                }
                if (await Task.WhenAny(bell, late) == late) return [];
            }
        }
        finally
        {
            lock (_gate) _here[device]--;
            Changed?.Invoke();
        }
    }

    /// <summary>Manda o conteudo. Se a ligacao cair, volta para a fila.</summary>
    public async Task<bool> Send(string device, string id, Func<long, Stream> start, CancellationToken stop)
    {
        Parcel p;
        lock (_gate)
        {
            if (_all.Find(x => x.Id == id && x.Device == device) is not { State: ParcelState.Waiting } found) return false;
            (p = found).State = ParcelState.Sending;
        }
        var end = ParcelState.Waiting;
        try
        {
            FileStream from;
            try { from = new(p.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 17, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { end = ParcelState.Failed; return false; }
            await using (from)
            {
                var (size, total) = (from.Length, 0L);
                var to = start(size);
                var buffer = new byte[1 << 17];
                for (int n; total < size && (n = await from.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, size - total)), stop)) > 0;)
                {
                    lock (_gate) if (!_all.Contains(p)) throw new OperationCanceledException(); // a pessoa cancelou
                    await to.WriteAsync(buffer.AsMemory(0, n), stop);
                    total += n;
                    if ((double)total / size is var part && part - p.Part >= 0.01) { p.Part = part; Changed?.Invoke(); }
                }
                end = ParcelState.Sending; // falta o celular dizer que guardou
                return true;
            }
        }
        finally
        {
            lock (_gate) if (p.State == ParcelState.Sending) (p.State, p.Part, p.Gone) = (end, end == ParcelState.Sending ? 1 : 0, end == ParcelState.Sending);
            if (end == ParcelState.Waiting) Ring(); else Changed?.Invoke();
        }
    }

    /// <summary>O celular guardou, ou nao conseguiu.</summary>
    public void Finish(string device, string id, bool ok)
    {
        Parcel p;
        lock (_gate)
        {
            if (_all.Find(x => x.Id == id && x.Device == device) is not { State: ParcelState.Sending } found) return;
            p = found;
            p.State = ok ? ParcelState.Done : ParcelState.Failed;
        }
        if (ok) Arrived?.Invoke(p);
        Changed?.Invoke();
    }

    void Ring()
    {
        TaskCompletionSource bell;
        lock (_gate) (bell, _bell) = (_bell, new(TaskCreationOptions.RunContinuationsAsynchronously));
        bell.SetResult();
        Changed?.Invoke();
    }
}
