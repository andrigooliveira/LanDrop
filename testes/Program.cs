using System.Text.RegularExpressions;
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
// Os recentes.
{
    void Must(string what, bool ok) { if (!ok) { bad++; Console.WriteLine("ERRO recentes: " + what); } }
    var dir = Directory.CreateTempSubdirectory("landrop").FullName;
    var r = new Recent(dir);
    for (var i = 0; i < Recent.Most + 5; i++) r.Add($@"C:\x\{i}.txt", i, "A", false);
    r.Add(@"C:\x\s.txt", 1, "A", true);
    Must("guarda so os ultimos", r.List(false).Count == Recent.Most && r.List(false)[0].Size == Recent.Most + 4 && r.List(true).Count == 1);
    r.Add(@"C:\X\20.txt", 7, "A", false);
    Must("repetido sobe sem duplicar", r.List(false).Count == Recent.Most && r.List(false)[0].Size == 7);
    Must("volta do disco", new Recent(dir).List(false).SequenceEqual(r.List(false)));
    r.Clear(false);
    Must("limpar so um lado", r.List(false).Count == 0 && new Recent(dir).List(true).Count == 1);
    foreach (var junk in new[] { "{", "null", "[null,{}]", "5" }) { File.WriteAllText(Path.Combine(dir, "recentes.json"), junk); Must("estragado " + junk, new Recent(dir).List(false).Count == 0); }
    Directory.Delete(dir, true);
}
// As traducoes: todo texto do codigo tem as suas, e nenhuma sobra.
{
    void Must(string what, bool ok) { if (!ok) { bad++; Console.WriteLine("ERRO idiomas: " + what); } }
    var root = Path.GetFullPath("..", Path.GetDirectoryName(Here())!);
    string Source(string file) => File.ReadAllText(Path.Combine(root, file));
    string[] Files(string folder, string pattern, bool deep = false) => Directory.GetFiles(Path.Combine(root, folder), pattern, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
    var lines = Lang.Lines().ToList();
    var texts = new Dictionary<string, int>();
    foreach (var c in lines)
    {
        Must("colunas: " + c[0], c.Length == Lang.All.Length && c.All(t => t.Trim() == t && t.Length > 0));
        string Holes(string t) => string.Join(',', Regex.Matches(t, @"\{\d\}").Select(m => m.Value).Order());
        Must("espacos: " + c[0], c.All(t => Holes(t) == Holes(c[0])));
        Must("repetido: " + c[0], texts.TryAdd(c[0], 0));
    }
    void Uses(string file, string text) { if (texts.ContainsKey(text)) texts[text]++; else Must($"sem traducao em {Path.GetFileName(file)}: {text}", false); }
    foreach (var f in Files("", "*.cs").Concat(Files("instalador", "*.cs")).Concat(Files("android/src", "*.java", true)))
        foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\b[Tt]r\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) Uses(f, m.Groups[1].Value);
    foreach (var f in Files("", "Settings*.xaml").Concat(Files("instalador", "*.xaml")))
        foreach (Match m in Regex.Matches(File.ReadAllText(f), "(?:Text|Content|Header|ToolTip|Title|AutomationProperties\\.Name)=\"([^\"{&][^\"]+)\"|TextBlock[^>]*>([^<>]*\\w[^<>]*)<Hyperlink"))
            if ((m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim() is var t && t is not ("LanDrop" or "Liquid Glass")) Uses(f, t);
    var page = Source("celular.html");
    foreach (Match m in Regex.Matches(page, @"\btr\('([^']*)'")) Uses("celular.html", m.Groups[1].Value);
    foreach (Match m in Regex.Matches(page[page.IndexOf("<header")..page.IndexOf("<script>")], ">([^<>]*\\w[^<>]*)<|(?:aria-label|placeholder)=\"([^\"]+)\"")) Uses("celular.html", m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
    foreach (var (text, times) in texts) Must("ninguem usa: " + text, times > 0);
    // Um texto com cara de portugues solto no codigo.
    foreach (var f in Files("", "*.cs").Concat(Files("android/src", "*.java", true)).Where(f => !f.EndsWith("Snapshots.cs")))
        foreach (var line in File.ReadLines(f).Where(l => !l.TrimStart().StartsWith('/') && !l.TrimStart().StartsWith('*')))
            foreach (Match m in Regex.Matches(Regex.Replace(line, "//.*", ""), "(?<![Tt]r\\()\"([^\"]*[À-ú][^\"]*)\"")) Must($"solto em {Path.GetFileName(f)}: {m.Groups[1].Value}", false);
    Lang.Use("ru");
    Must("trocar", Lang.Tr("Fechar") == "Закрыть" && Lang.Tr("Abrir {0}", "{0}") == "Открыть {0}" && Lang.Tr("nada disso") == "nada disso");
    Lang.Use("pt");
    Must("portugues", Lang.Tr("Fechar") == "Fechar");
    static string Here([System.Runtime.CompilerServices.CallerFilePath] string at = "") => at;
}
Console.WriteLine(bad == 0 ? "tudo ok" : $"{bad} erros");
return bad;
