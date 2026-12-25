using System.IO;
using System.Windows;

namespace LanDrop;

public static class Program
{
    const int Port = 47800;

    /// <summary>"--teste pasta": outra porta, so neste PC, com tudo guardado na pasta dada.</summary>
    [STAThread]
    public static void Main(string[] args)
    {
        var test = args is ["--teste", var dir] ? Path.GetFullPath(dir) : null;
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "LanDrop.Abrir" + (test is null ? "" : ".Teste"), out var first);
        if (!first) { wake.Set(); return; } // ja esta aberto: so mostra o QR code

        var home = test ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".landrop");
        Settings.Load(home);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Start(app);
        var inbox = new Inbox(test is null ? Inbox.Default() : Path.Combine(test, "recebidos"));
        var pairing = new Pairing(home);
        var card = new Card(inbox, test is null);
        var server = new Server(inbox, pairing, card, test is null ? Port : Port + 1, test is not null);

        PairWindow? window = null;
        void Pair()
        {
            if (window is null)
            {
                window = new PairWindow(server, pairing);
                window.Closed += (_, _) => window = null;
                window.Show();
            }
            window.Activate();
        }
        SettingsWindow? settings = null;
        void Adjust()
        {
            if (settings is null)
            {
                settings = new SettingsWindow(inbox, pairing, server, card, Pair);
                settings.Closed += (_, _) => settings = null;
                settings.Show();
            }
            if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
            settings.Activate();
        }
        Tray? tray = null;
        card.Greeted += () => window?.Connected();

        try
        {
            // Fora da thread da tela, para a espera nao travar.
            Task.Run(() => server.Start(test is null ? null : web => Snapshots.Map(web, app, card, () => window, () => { Adjust(); return settings!; }, () => tray!.Menu))).GetAwaiter().GetResult();
        }
        catch (IOException)
        {
            MessageBox.Show($"Outro programa está usando a porta {Port}. Feche-o e abra o LanDrop de novo.", "LanDrop");
            return;
        }

        tray = new Tray(Pair, Adjust, inbox, app.Shutdown);
        ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => app.Dispatcher.BeginInvoke(Pair), null, -1, false);
        if (pairing.First) app.Dispatcher.BeginInvoke(Pair);
        app.Run();
        Settings.Current.Flush();
        tray.Dispose();
    }
}
