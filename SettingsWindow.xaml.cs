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
    readonly Card _card;
    readonly Action _pair;

    public SettingsWindow(Inbox inbox, Pairing pairing, Server server, Card card, Action pair)
    {
        (_inbox, _pairing, _card, _pair) = (inbox, pairing, card, pair);
        InitializeComponent();
        DataContext = Settings.Current;
        MaxHeight = SystemParameters.WorkArea.Height;
        ShowUpdate();
        ShowFolder();
        PlaceText.Text = server.Place;
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey)) StartupBox.IsChecked = run?.GetValue("LanDrop") is not null;
        SourceInitialized += (_, _) => PaintTitleBar();
        Theme.Changed += PaintTitleBar;
        Settings.Changed += Preview;
        Closed += (_, _) => { Theme.Changed -= PaintTitleBar; Settings.Changed -= Preview; Settings.Current.Flush(); };
    }

    /// <summary>Quem mexe no cartao ve o cartao.</summary>
    void Preview(string name)
    {
        if (name is nameof(Settings.Corner) or nameof(Settings.Scale) or nameof(Settings.Rounding) or nameof(Settings.Opacity)) _card.Sample();
    }

    void ShowFolder() => FolderText.ToolTip = FolderText.Text = _inbox.Folder;

    void OnSample(object s, RoutedEventArgs e) => _card.Sample();
    void OnPair(object s, RoutedEventArgs e) => _pair();

    void ShowUpdate(string? note = null)
    {
        VersionText.Text = $"Versão {Updater.Current}" + (note is null ? "" : " · " + note);
        UpdateButton.Content = Updater.Available is { } r ? $"Atualizar para {r.Version}" : "Procurar";
    }

    async void OnUpdate(object s, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        try
        {
            if (Updater.Available is { } release)
            {
                if (await Updater.Install(release, p => VersionText.Text = $"Baixando… {p:P0}")) Updater.Restart();
            }
            else ShowUpdate(await Updater.Check() is null ? "é a mais nova" : "há uma nova");
        }
        catch (Exception x) when (Updater.IsExpected(x)) { ShowUpdate(x is InvalidDataException ? x.Message : "não deu para atualizar"); }
        finally { UpdateButton.IsEnabled = true; }
    }

    void OnFolder(object s, RoutedEventArgs e)
    {
        var d = new OpenFolderDialog { Title = "Onde guardar o que chega" };
        if (d.ShowDialog(this) != true) return;
        Settings.Current.Folder = d.FolderName;
        ShowFolder();
    }

    void OnRenew(object s, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, "Os celulares conectados vão precisar ler o QR code de novo.", "Trocar o código?", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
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
