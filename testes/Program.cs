using LanDrop;

// "qr texto": imprime a mascara e o desenho, para comparar com outra biblioteca.
if (args is ["qr", var text])
{
    var m = Qr.Encode(text, out var mask);
    Console.WriteLine(mask);
    for (var y = 0; y < m.GetLength(0); y++) Console.WriteLine(string.Concat(Enumerable.Range(0, m.GetLength(1)).Select(x => m[y, x] ? '1' : '0')));
    return 0;
}

var bad = 0;
foreach (var (given, wanted) in new[]
{
    ("foto.jpg", "foto.jpg"), (@"..\..\Windows\a.exe", "a.exe"), ("../../b.txt", "b.txt"), ("C:\\c.txt", "c.txt"), ("a:b?.png", "a_b_.png"),
    ("", "arquivo"), ("..", "arquivo"), ("CON.txt", "_CON.txt"), ("nul", "_nul"), ("nome. . ", "nome"), ("férias ção.jpg", "férias ção.jpg"), (".env", "arquivo.env"),
})
    if (Inbox.Clean(given) is var got && got != wanted) { bad++; Console.WriteLine($"ERRO '{given}': veio '{got}', esperado '{wanted}'"); }
Console.WriteLine(bad == 0 ? "nomes: ok" : $"nomes: {bad} erros");
return bad;
