using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace LanDrop.Setup;

/// <summary>Onde cada coisa fica. LANDROP_SETUP_TESTE leva tudo para uma pasta de testes e nao mexe no LanDrop aberto.</summary>
public static class Places
{
    static readonly string? Test = Environment.GetEnvironmentVariable("LANDROP_SETUP_TESTE");
    static readonly string EntryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LanDrop" + (Testing ? "-teste" : "");
    const string LinkName = "LanDrop.lnk";

    public static bool Testing => !string.IsNullOrEmpty(Test);

    static string Folder(string test, Environment.SpecialFolder real) => Testing ? Directory.CreateDirectory(Path.Combine(Test, test)).FullName : Environment.GetFolderPath(real);

    /// <summary>Dentro da conta do usuario: nao pede administrador, e o app consegue se atualizar sozinho.</summary>
    public static string DefaultTarget => Path.Combine(Folder("local", Environment.SpecialFolder.LocalApplicationData), "Programs", "LanDrop");
    static string Desktop => Folder("desktop", Environment.SpecialFolder.DesktopDirectory);
    static string Programs => Folder("programas", Environment.SpecialFolder.Programs);

    /// <summary>Ajustes, fixados e icones do usuario.</summary>
    public static string Data => Environment.GetEnvironmentVariable("LANDROP_HOME") ?? Path.Combine(Folder("perfil", Environment.SpecialFolder.UserProfile), ".landrop");

    // ---- Instalacao registrada no Windows ----

    /// <summary>A pasta instalada, ou null.</summary>
    public static string? Installed()
    {
        using var key = Registry.CurrentUser.OpenSubKey(EntryPath);
        return key?.GetValue("InstallLocation") is string folder && File.Exists(Path.Combine(folder, "LanDrop.exe")) ? folder : null;
    }

    /// <summary>Faz o LanDrop aparecer em Aplicativos instalados.</summary>
    public static void Register(string folder, string version)
    {
        using var key = Registry.CurrentUser.CreateSubKey(EntryPath);
        key.SetValue("DisplayName", "LanDrop");
        key.SetValue("DisplayVersion", version);
        key.SetValue("Publisher", "Andrigo Oliveira");
        key.SetValue("DisplayIcon", Path.Combine(folder, "LanDrop.exe"));
        key.SetValue("InstallLocation", folder);
        key.SetValue("UninstallString", $"\"{Path.Combine(folder, "Desinstalar.exe")}\"");
        key.SetValue("URLInfoAbout", "https://github.com/andrigooliveira/LanDrop");
        key.SetValue("EstimatedSize", (int)(new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024));
        key.SetValue("NoModify", 1);
        key.SetValue("NoRepair", 1);
    }

    public static void Unregister(string folder)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(EntryPath))
            if (key?.GetValue("InstallLocation") is not string registered || !Same(registered, folder)) return;
        Registry.CurrentUser.DeleteSubKeyTree(EntryPath, false);
    }

    public static bool Same(string a, string b) =>
        Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    // ---- Atalhos ----

    static string[] LinksIn(string folder) => Directory.GetFiles(folder, "*.lnk")
        .Where(l => ShellLink.Target(l) is { Length: > 0 } t && Path.GetFileName(t).Equals("LanDrop.exe", StringComparison.OrdinalIgnoreCase)).ToArray();

    /// <summary>A mesma entrada do registro que os Ajustes do app ligam e desligam.</summary>
    const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string RunName = "LanDrop" + (Testing ? "-teste" : "");

    static string? StartupCommand { get { using var key = Registry.CurrentUser.OpenSubKey(RunPath); return key?.GetValue(RunName) as string; } }

    public static bool StartsWithWindows => StartupCommand is not null;

    public static bool OnDesktop => LinksIn(Desktop).Length > 0;

    public static void WriteLinks(string folder, bool desktop, bool startup)
    {
        var exe = Path.Combine(folder, "LanDrop.exe");
        ShellLink.Create(Path.Combine(Programs, LinkName), exe);
        if (desktop) ShellLink.Create(Path.Combine(Desktop, LinkName), exe);
        using var key = Registry.CurrentUser.CreateSubKey(RunPath);
        if (startup) key.SetValue(RunName, $"\"{exe}\"");
        else key.DeleteValue(RunName, false);
    }

    /// <summary>Tira so os atalhos que levam a esta pasta.</summary>
    public static void RemoveLinks(string folder)
    {
        foreach (var place in new[] { Desktop, Programs })
            foreach (var link in LinksIn(place))
                if (Same(Path.GetDirectoryName(ShellLink.Target(link)), folder)) File.Delete(link);
        if (StartupCommand is { } command && Same(Path.GetDirectoryName(command.Trim('"')), folder))
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunPath, true);
            key.DeleteValue(RunName, false);
        }
    }
}
