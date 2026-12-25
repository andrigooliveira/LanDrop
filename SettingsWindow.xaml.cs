using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using Microsoft.Win32;

namespace LanDrop;

public partial class SettingsWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Inbox _inbox;
    readonly Pairing _pairing;
    readonly Devices _devices;
    readonly Card _card;
    readonly Action _pair;
    readonly Action<string?> _send;
    readonly Func<bool> _busy;

    public SettingsWindow(Inbox inbox, Pairing pairing, Devices devices, Server server, Card card, Action pair, Action<string?> send, Func<bool> busy)
    {
        (_inbox, _pairing, _devices, _card, _pair, _send, _busy) = (inbox, pairing, devices, card, pair, send, busy);
        InitializeComponent();
        Lang.Apply(this);
        ShowLanguage();
        DataContext = Settings.Current;
        MaxHeight = SystemParameters.WorkArea.Height;
        ShowUpdate();
        ShowFolder();
        ShowGlass();
        ShowDevices();
        if (!GlassPane.Supported)
        {
            BackdropBox.IsEnabled = false;
            GlassNote.Text = Tr("Vidro e Liquid Glass precisam do Windows 11.");
        }
        PlaceText.Text = server.Place;
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey)) StartupBox.IsChecked = run?.GetValue("LanDrop") is not null;
        SourceInitialized += (_, _) => PaintTitleBar();
        Theme.Changed += PaintTitleBar;
        Settings.Changed += Preview;
        devices.Changed += DevicesChanged;
        Closed += (_, _) => { Theme.Changed -= PaintTitleBar; Settings.Changed -= Preview; devices.Changed -= DevicesChanged; Settings.Current.Flush(); };
    }

    /// <summary>Quem mexe no cartao ve o cartao.</summary>
    void Preview(string name)
    {
        if (name == nameof(Settings.Backdrop)) ShowGlass();
        if (name is nameof(Settings.Outline) or nameof(Settings.Backdrop) or nameof(Settings.GlassTint) or nameof(Settings.Frost) or nameof(Settings.GlassBlur) or nameof(Settings.GlassDepth)
            or nameof(Settings.GlassBezel) or nameof(Settings.GlassDispersion) or nameof(Settings.Corner) or nameof(Settings.Scale) or nameof(Settings.Rounding) or nameof(Settings.Opacity)) _card.Sample();
    }

    void ShowFolder() => FolderText.ToolTip = FolderText.Text = _inbox.Folder;

    /// <summary>So os controles que valem para o fundo escolhido.</summary>
    void ShowGlass()
    {
        static Visibility On(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
        GlassRows.Visibility = On(GlassPane.Active);
        LiquidRows.Visibility = On(GlassPane.Liquid);
        FrostRows.Visibility = On(!GlassPane.Liquid);
        OpacityRows.Visibility = On(!GlassPane.Active);
    }

    void DevicesChanged() => Dispatcher.BeginInvoke(ShowDevices);

    void ShowDevices()
    {
        DeviceRows.Children.Clear();
        foreach (var d in _devices.All)
        {
            if (DeviceRows.Children.Count > 0) DeviceRows.Children.Add(new System.Windows.Shapes.Rectangle { Style = (Style)FindResource("RowLine") });
            var icon = new Image { Style = (Style)FindResource("RowIcon"), Width = 26, Height = 26 };
            icon.SetResourceReference(Image.SourceProperty, d.Kind == "tablet" ? "Icon.tablet" : "Icon.phone");
            var seen = Ui.Text(12, dim: true);
            seen.Text = Ago(d.Seen.ToLocalTime());
            var name = new TextBlock { Text = d.Name, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 230 };
            var remove = new Button { Content = Tr("Remover"), Style = (Style)FindResource("PlainButton"), VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(remove, Tr("Remover {0}", d.Name));
            remove.Click += (_, _) =>
            {
                if (MessageBox.Show(this, Tr("Ele não vai mais conseguir enviar para este PC até conectar de novo."), Tr("Remover {0}?", d.Name), MessageBoxButton.OKCancel) == MessageBoxResult.OK) _devices.Remove(d.Id);
            };
            var send = new Button { Content = Tr("Enviar…"), Style = (Style)FindResource("PlainButton"), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0) };
            System.Windows.Automation.AutomationProperties.SetName(send, Tr("Enviar para {0}", d.Name));
            send.Click += (_, _) => _send(d.Id);
            DockPanel.SetDock(send, Dock.Right);
            DockPanel.SetDock(remove, Dock.Right);
            DeviceRows.Children.Add(new DockPanel { Height = 50, Children = { icon, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, seen } }, remove, send } });
        }
        if (DeviceRows.Children.Count > 0) return;
        var none = Ui.Text(13, dim: true);
        (none.Text, none.Margin) = (Tr("Nenhum ainda"), new(0, 11, 0, 11));
        DeviceRows.Children.Add(none);
    }

    static string Ago(DateTime t) => t.Date == DateTime.Today ? Tr("Visto hoje às {0}", t.ToString("t")) : t.Date == DateTime.Today.AddDays(-1) ? Tr("Visto ontem às {0}", t.ToString("t")) : Tr("Visto em {0}", t.ToString("d"));

    // ---- Idioma ----

    static Image Flag(string code) => new() { Source = Flags.Get(code), Width = 20, Height = 14 };

    void ShowLanguage()
    {
        var name = Lang.All.First(l => l.Code == Lang.Code).Name;
        var flag = Flag(Lang.Code);
        flag.Margin = new(0, 1, 7, 0);
        LanguageButton.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { flag, new TextBlock { Text = name } } };
        System.Windows.Automation.AutomationProperties.SetName(LanguageButton, Tr("Idioma") + ": " + name);
    }

    /// <summary>Cada lingua com o proprio nome, para quem caiu na errada achar a sua.</summary>
    void OnLanguage(object s, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = LanguageButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var (code, name, _) in Lang.All)
        {
            var item = new MenuItem { Header = name, Icon = Flag(code), InputGestureText = code == Lang.Code ? "✓" : "" };
            item.Click += (_, _) => ChangeLanguage(code);
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    /// <summary>Os textos ja estao espalhados pelas janelas abertas: reabrir e o jeito seguro de trocar todos.</summary>
    void ChangeLanguage(string code)
    {
        if (code == Lang.Code) return;
        if (_busy()) { MessageBox.Show(this, Tr("Espere os envios terminarem para trocar o idioma."), "LanDrop"); return; }
        try { Lang.Use(code); Lang.Save(); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { MessageBox.Show(this, x.Message, "LanDrop"); return; }
        Updater.Restart("--ajustes");
    }

    void OnResetGlass(object s, RoutedEventArgs e) => Settings.Current.ResetGlass();
    void OnSample(object s, RoutedEventArgs e) => _card.Sample();
    void OnPair(object s, RoutedEventArgs e) => _pair();

    void ShowUpdate(string? note = null)
    {
        VersionText.Text = Tr("Versão {0}", Updater.Current) + (note is null ? "" : " · " + note);
        UpdateButton.Content = Updater.Available is { } r ? Tr("Atualizar para {0}", r.Version) : Tr("Procurar");
    }

    async void OnUpdate(object s, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        try
        {
            if (Updater.Available is { } release)
            {
                if (await Updater.Install(release, p => VersionText.Text = Tr("Baixando… {0}", p.ToString("P0")))) Updater.Restart();
            }
            else ShowUpdate(await Updater.Check() is null ? Tr("é a mais nova") : Tr("há uma nova"));
        }
        catch (Exception x) when (Updater.IsExpected(x)) { ShowUpdate(x is InvalidDataException ? x.Message : Tr("não deu para atualizar")); }
        finally { UpdateButton.IsEnabled = true; }
    }

    void OnFolder(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = Tr("Onde guardar o que chega") };
        if (d.ShowDialog(this) != true) return;
        Settings.Current.Folder = d.FolderName;
        ShowFolder();
    }

    void OnRenew(object s, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, Tr("Os celulares conectados vão precisar ler o QR code de novo."), Tr("Trocar o código?"), MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
        _pairing.Renew();
        _pair();
    }

    void OnStartup(object s, RoutedEventArgs e)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (StartupBox.IsChecked == true) run.SetValue("LanDrop", $"\"{Environment.ProcessPath}\"");
        else run.DeleteValue("LanDrop", false);
    }

    void PaintTitleBar()
    {
        const int immersiveDarkMode = 20;
        var dark = Theme.IsLight ? 0 : 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, immersiveDarkMode, ref dark, sizeof(int));
    }

    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint h, int what, ref int value, int size);
}

/// <summary>Liga cada botao de um grupo a um valor.</summary>
public sealed class OptionConverter : IValueConverter
{
    public object Convert(object? value, Type target, object? parameter, CultureInfo culture) => value?.ToString() == parameter as string;

    public object ConvertBack(object? value, Type target, object? parameter, CultureInfo culture) =>
        value is not true ? Binding.DoNothing : target.IsEnum ? Enum.Parse(target, (string)parameter!) : System.Convert.ChangeType(parameter!, target, CultureInfo.InvariantCulture);
}
