using System.IO;
using System.Security.Cryptography;
using System.Text;
using LanDrop;

switch (args)
{
    // Imprime a mascara e o desenho, para comparar com outra biblioteca.
    case ["qr", var text]:
        var m = Qr.Encode(text, out var mask);
        Console.WriteLine(mask);
        for (var y = 0; y < m.GetLength(0); y++) Console.WriteLine(string.Concat(Enumerable.Range(0, m.GetLength(1)).Select(x => m[y, x] ? '1' : '0')));
        return 0;
    // Cria a chave que assina as atualizacoes e imprime a parte publica. Nunca troca uma que ja existe.
    case ["chave", var file]:
        using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
        {
            using (var to = new FileStream(file, FileMode.CreateNew)) to.Write(Encoding.ASCII.GetBytes(key.ExportPkcs8PrivateKeyPem()));
            Console.WriteLine(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        }
        return 0;
    case ["assinar", var file, var version, var hash]:
        using (var key = ECDsa.Create())
        {
            key.ImportFromPem(File.ReadAllText(file));
            Console.WriteLine(Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes($"LanDrop|{version}|{hash}"), HashAlgorithmName.SHA256)));
        }
        return 0;
}

var bad = 0;
foreach (var (given, wanted) in new[]
{
    ("foto.jpg", "foto.jpg"), (@"..\..\Windows\a.exe", "a.exe"), ("../../b.txt", "b.txt"), ("C:\\c.txt", "c.txt"), ("a:b?.png", "a_b_.png"),
    ("", "arquivo"), ("..", "arquivo"), ("CON.txt", "_CON.txt"), ("nul", "_nul"), ("nome. . ", "nome"), ("férias ção.jpg", "férias ção.jpg"), (".env", "arquivo.env"),
})
    if (Inbox.Clean(given) is var got && got != wanted) { bad++; Console.WriteLine($"ERRO '{given}': veio '{got}', esperado '{wanted}'"); }
Console.WriteLine($"nomes: {bad} erros");

using (var key = ECDsa.Create(ECCurve.NamedCurves.nistP256))
{
    var pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    var good = Convert.ToBase64String(key.SignData("LanDrop|1.0.0|abc"u8, HashAlgorithmName.SHA256));
    foreach (var (name, ok, wanted) in new[]
    {
        ("certa", Updater.Signed(pub, "1.0.0", "abc", good), true), ("outra versao", Updater.Signed(pub, "1.0.1", "abc", good), false),
        ("outro hash", Updater.Signed(pub, "1.0.0", "abd", good), false), ("vazia", Updater.Signed(pub, "1.0.0", "abc", ""), false), ("lixo", Updater.Signed(pub, "1.0.0", "abc", "@@"), false),
    })
        if (ok != wanted) { bad++; Console.WriteLine($"ERRO assinatura {name}"); }
}
// O encontro sem QR code.
{
    void Must(string what, bool ok) { if (!ok) { bad++; Console.WriteLine("ERRO encontro: " + what); } }
    byte[] print = RandomNumberGenerator.GetBytes(32), mine = RandomNumberGenerator.GetBytes(16);
    var brief = TimeSpan.FromMilliseconds(50);
    Meeting.Guest? asked = null;
    var m = new Meeting(print);
    m.Asked += g => asked = g;
    Must("vetor igual ao do app", Meeting.CodeOf(new byte[32], new byte[16], new byte[16]) == "348246");
    var a = m.Begin("A", "celular", Meeting.Commit(mine))!;
    Must("um por vez", m.Begin("B", "celular", Meeting.Commit(mine)) is null);
    Must("sem revelar nao ha chave", await m.Wait(a.Id, brief, default) == (false, null));
    Must("revelar certo", m.Reveal(a.Id, mine) && asked == a && a.Code == Meeting.CodeOf(print, mine, a.Number));
    Must("revelar duas vezes", !m.Reveal(a.Id, mine));
    Must("sem resposta", await m.Wait(a.Id, brief, default) == (true, null));
    Must("outro numero", await m.Wait("x", brief, default) == (false, null));
    m.Decide(a, true);
    Must("aceito", await m.Wait(a.Id, brief, default) == (true, a));
    Must("so uma vez", await m.Wait(a.Id, brief, default) == (false, null));
    asked = null;
    var b = m.Begin("B", "celular", Meeting.Commit(mine))!;
    Must("trocar o sorteio", !m.Reveal(b.Id, RandomNumberGenerator.GetBytes(16)) && asked is null);
    var c = m.Begin("C", "celular", Meeting.Commit(mine))!;
    m.Reveal(c.Id, mine);
    m.Decide(c, false);
    Must("recusado", await m.Wait(c.Id, brief, default) == (false, null));
    Must("pausa depois da recusa", m.Begin("D", "celular", Meeting.Commit(mine)) is null);
}
Console.WriteLine(bad == 0 ? "tudo ok" : $"{bad} erros");
return bad;
