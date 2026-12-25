using System.Diagnostics;
using System.IO;
using System.Windows;

namespace LanDrop;

public static class Program
{
    const int Port = 47800;

    /// <summary>"--depois-de numero": espera esse processo sair (atualizacao). "--teste pasta": outra porta, so neste PC, com tudo guardado na pasta dada.</summary>
    [STAThread]
    public static void Main(string[] args)
    {
        string? After(string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
        if (int.TryParse(After("--depois-de"), out var old))
            try { using var p = Process.GetProcessById(old); p.WaitForExit(15000); }
            catch (ArgumentException) { } // ja saiu
        var test = After("--teste") is { } dir ? Path.GetFullPath(dir) : null;
        EventWaitHandle Claim(out bool mine) => new(false, EventResetMode.AutoReset, "LanDrop.Abrir" + (test is null ? "" : ".Teste"), out mine);
        var claim = Claim(out var first);
        // O Windows da o processo antigo como encerrado um pouco antes de soltar o que ele usava. Sem esperar, os dois sairiam.
        for (var i = 0; !first && old > 0 && i < 100; i++)
        {
            claim.Dispose();
            Thread.Sleep(100);
            claim = Claim(out first);
        }
        using var wake = claim;
        if (!first) { wake.Set(); return; } // ja esta aberto: so mostra a janela

        var home = test ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".landrop");
        Settings.Load(home);
        Lang.Folder = home;
        Lang.Start();
        Lang.Everywhere();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Start(app);
        var inbox = new Inbox(test is null ? Inbox.Default() : Path.Combine(test, "recebidos"));
        var pairing = new Pairing(home);
        var card = new Card(inbox, test is null);
        var devices = new Devices(home, pairing);
        var outbox = new Outbox();
        var recent = new Recent(home);
        outbox.Arrived += p => recent.Add(p.Path, new FileInfo(p.Path) is { Exists: true } f ? f.Length : 0, devices.All.Find(d => d.Id == p.Device)?.Name, sent: true);
        devices.Changed += () => outbox.Forget(id => devices.KeyOf(id) is not null);
        var server = new Server(inbox, pairing, devices, outbox, recent, Identity.Load(home), card, test is null ? Port : Port + 1, test is not null);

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
        SendWindow? sending = null;
        void Send(string? to)
        {
            if (sending is null)
            {
                sending = new SendWindow(devices, outbox, Pair, to);
                sending.Closed += (_, _) => sending = null;
                sending.Show();
            }
            sending.Activate();
        }
        SettingsWindow? settings = null;
        void Adjust()
        {
            if (settings is null)
            {
                settings = new SettingsWindow(inbox, pairing, devices, server, card, Pair, Send, () => !card.Idle || outbox.Busy);
                settings.Closed += (_, _) => settings = null;
                settings.Show();
            }
            if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
            settings.Activate();
        }
        // O clique no icone. Sem nenhum dispositivo, so ha uma coisa a fazer: conectar.
        HomeWindow? front = null;
        var left = 0L;
        void Home()
        {
            if (devices.All.Count == 0) { Pair(); return; }
            // Clicar no icone com a tela aberta ja a fechou, ao tirar o foco dela: nao abre de novo.
            if (front is null && Environment.TickCount64 - left < 300) return;
            if (front is null)
            {
                front = new HomeWindow(devices, outbox, recent, inbox, Pair, Send, Adjust, test is not null);
                front.Closed += (_, _) => (front, left) = (null, Environment.TickCount64);
                front.Show();
            }
            front.Activate();
        }
        Tray? tray = null;
        card.Greeted += () => window?.Connected();
        AskWindow? ask = null;
        server.Meeting.Asked += g => app.Dispatcher.BeginInvoke(() =>
        {
            var mine = ask = new AskWindow(g, yes => server.Meeting.Decide(g, yes));
            mine.Closed += (_, _) => { if (ask == mine) ask = null; };
            mine.Show();
        });
        server.Meeting.Ended += (_, joined) => app.Dispatcher.BeginInvoke(() => ask?.End(joined));

        try
        {
            // Fora da thread da tela, para a espera nao travar.
            Task.Run(() => server.Start(test is null ? null : web => Snapshots.Map(web, app, card, () => { Pair(); return window; }, () => { Adjust(); return settings!; }, () => tray!.Menu, () => ask, () => { Send(null); return sending!; }, () => { Home(); return front; }))).GetAwaiter().GetResult();
        }
        catch (IOException)
        {
            MessageBox.Show(Tr("Outro programa está usando a porta {0}. Feche-o e abra o LanDrop de novo.", Port), "LanDrop");
            return;
        }

        new Beacon(pairing, test is null ? Port : Port + 1, test is not null).Start();
        tray = new Tray(Home, Pair, () => Send(null), Adjust, inbox, app.Shutdown);
        ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => app.Dispatcher.BeginInvoke(Home), null, -1, false);
        // O instalador fecha o app por aqui.
        using var leave = new EventWaitHandle(false, EventResetMode.AutoReset, "LanDrop.Sair" + (test is null ? "" : ".Teste"));
        ThreadPool.RegisterWaitForSingleObject(leave, (_, _) => app.Dispatcher.BeginInvoke(new Action(app.Shutdown)), null, -1, true);
        Updater.Start(test is null ? [] : ["--teste", test], () => card.Idle && window is null && front is null && settings is null && ask is null && sending is null && !outbox.Busy, test is null ? null : Environment.GetEnvironmentVariable("LANDROP_ATUALIZAR_DE"));
        if (args.Contains("--ajustes")) app.Dispatcher.BeginInvoke(Adjust); // reabriu para trocar de idioma
        if (pairing.First) app.Dispatcher.BeginInvoke(Pair);
        app.Run();
        Settings.Current.Flush();
        tray.Dispose();
    }
}
