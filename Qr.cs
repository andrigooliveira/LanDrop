using System.Text;

namespace LanDrop;

/// <summary>QR code em modo byte, correcao L, versoes 1 a 5 (ate 106 bytes): o bastante para um endereco local.</summary>
public static class Qr
{
    static readonly int[] DataWords = [19, 34, 55, 80, 108], EccWords = [7, 10, 15, 20, 26];

    public static bool[,] Encode(string text) => Encode(text, out _);

    public static bool[,] Encode(string text, out int mask)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var v = Array.FindIndex(DataWords, d => bytes.Length + 2 <= d);
        if (v < 0) throw new ArgumentException("Texto longo demais para o QR code.");
        var words = Words(bytes, DataWords[v], EccWords[v]);
        var n = 21 + v * 4;
        var dark = new bool[n, n]; // [linha, coluna]
        var fixedCell = new bool[n, n];
        Patterns(dark, fixedCell, n, v);
        Place(dark, fixedCell, n, words);

        bool[,]? best = null;
        var (low, chosen) = (int.MaxValue, 0);
        for (var m = 0; m < 8; m++)
        {
            var c = (bool[,])dark.Clone();
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                    if (!fixedCell[y, x] && Masked(m, y, x)) c[y, x] = !c[y, x];
            Format(c, n, m);
            var p = Penalty(c, n);
            if (p < low) (low, best, chosen) = (p, c, m);
        }
        mask = chosen;
        return best!;
    }

    static byte[] Words(byte[] bytes, int dataLen, int eccLen)
    {
        var bits = new List<bool>();
        void Put(int value, int count) { for (var i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) == 1); }
        Put(4, 4);
        Put(bytes.Length, 8);
        foreach (var b in bytes) Put(b, 8);
        Put(0, Math.Min(4, dataLen * 8 - bits.Count));
        while (bits.Count % 8 != 0) bits.Add(false);
        for (var pad = 0xEC; bits.Count < dataLen * 8; pad ^= 0xEC ^ 0x11) Put(pad, 8);

        var all = new byte[dataLen + eccLen];
        for (var i = 0; i < dataLen * 8; i++) if (bits[i]) all[i / 8] |= (byte)(128 >> i % 8);

        // Reed-Solomon: o resto da divisao pelo polinomio gerador.
        var gen = new byte[eccLen];
        gen[^1] = 1;
        byte root = 1;
        for (var i = 0; i < eccLen; i++, root = Mul(root, 2))
            for (var j = 0; j < eccLen; j++)
                gen[j] = (byte)(Mul(gen[j], root) ^ (j + 1 < eccLen ? gen[j + 1] : 0));
        var rest = new byte[eccLen];
        for (var i = 0; i < dataLen; i++)
        {
            var f = (byte)(all[i] ^ rest[0]);
            Array.Copy(rest, 1, rest, 0, eccLen - 1);
            rest[^1] = 0;
            for (var j = 0; j < eccLen; j++) rest[j] ^= Mul(gen[j], f);
        }
        rest.CopyTo(all, dataLen);
        return all;
    }

    static byte Mul(byte a, byte b)
    {
        var z = 0;
        for (var i = 7; i >= 0; i--) z = (z << 1) ^ ((z >> 7) * 0x11D) ^ ((b >> i & 1) * a);
        return (byte)z;
    }

    static void Patterns(bool[,] c, bool[,] f, int n, int v)
    {
        void Set(int y, int x, bool on) { if (y >= 0 && x >= 0 && y < n && x < n) (c[y, x], f[y, x]) = (on, true); }
        for (var i = 0; i < n; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        foreach (var (cy, cx) in new[] { (3, 3), (3, n - 4), (n - 4, 3) })
            for (var dy = -4; dy <= 4; dy++)
                for (var dx = -4; dx <= 4; dx++)
                    Set(cy + dy, cx + dx, Math.Max(Math.Abs(dy), Math.Abs(dx)) is not (2 or 4));
        if (v > 0)
            for (var dy = -2; dy <= 2; dy++)
                for (var dx = -2; dx <= 2; dx++)
                    Set(n - 7 + dy, n - 7 + dx, Math.Max(Math.Abs(dy), Math.Abs(dx)) != 1);
        // Reserva o lugar do formato, escrito depois para cada mascara.
        for (var i = 0; i < 9; i++)
        {
            if (i != 6) { f[8, i] = true; f[i, 8] = true; }
            if (i < 8) { f[8, n - 1 - i] = true; f[n - 1 - i, 8] = true; }
        }
    }

    static void Place(bool[,] c, bool[,] f, int n, byte[] words)
    {
        var i = 0;
        for (var right = n - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var step = 0; step < n; step++)
                for (var k = 0; k < 2; k++)
                {
                    var x = right - k;
                    var y = (right + 1 & 2) == 0 ? n - 1 - step : step;
                    if (f[y, x] || i >= words.Length * 8) continue;
                    c[y, x] = (words[i / 8] >> 7 - i % 8 & 1) == 1;
                    i++;
                }
        }
    }

    static bool Masked(int m, int y, int x) => m switch
    {
        0 => (x + y) % 2 == 0,
        1 => y % 2 == 0,
        2 => x % 3 == 0,
        3 => (x + y) % 3 == 0,
        4 => (x / 3 + y / 2) % 2 == 0,
        5 => x * y % 2 + x * y % 3 == 0,
        6 => (x * y % 2 + x * y % 3) % 2 == 0,
        _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
    };

    static void Format(bool[,] c, int n, int mask)
    {
        var data = 1 << 3 | mask; // 01 = correcao L
        var rem = data;
        for (var i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        var bits = (data << 10 | rem) ^ 0x5412;
        bool Bit(int i) => (bits >> i & 1) == 1;
        for (var i = 0; i <= 5; i++) c[i, 8] = Bit(i);
        (c[7, 8], c[8, 8], c[8, 7]) = (Bit(6), Bit(7), Bit(8));
        for (var i = 9; i < 15; i++) c[8, 14 - i] = Bit(i);
        for (var i = 0; i < 8; i++) c[8, n - 1 - i] = Bit(i);
        for (var i = 8; i < 15; i++) c[n - 15 + i, 8] = Bit(i);
        c[n - 8, 8] = true;
    }

    /// <summary>Quanto o desenho atrapalha a leitura: sequencias longas, blocos cheios, falsos cantos e desequilibrio.</summary>
    static int Penalty(bool[,] c, int n)
    {
        var (total, dark) = (0, 0);
        for (var a = 0; a < n; a++)
            foreach (var flip in new[] { false, true })
            {
                bool At(int b) => flip ? c[b, a] : c[a, b];
                var (run, window) = (0, 0);
                for (var b = 0; b < n; b++)
                {
                    run = b > 0 && At(b) == At(b - 1) ? run + 1 : 1;
                    if (run == 5) total += 3; else if (run > 5) total++;
                    window = (window << 1 | (At(b) ? 1 : 0)) & 0x7FF;
                    if (b >= 10 && window is 0x5D0 or 0x05D) total += 40;
                }
            }
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                if (c[y, x]) dark++;
                if (y > 0 && x > 0 && c[y, x] == c[y - 1, x] && c[y, x] == c[y, x - 1] && c[y, x] == c[y - 1, x - 1]) total += 3;
            }
        return total + Math.Abs(dark * 20 - n * n * 10) / (n * n) * 10;
    }
}
