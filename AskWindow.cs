using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LanDrop;

/// <summary>Um celular achou este PC pela busca: a pessoa confere o codigo e decide.</summary>
public sealed class AskWindow : Window
{
    readonly TextBlock _note = Ui.Text(13, dim: true);
    readonly StackPanel _buttons;
    readonly Action<bool> _decide;
    bool _decided;

    public string Code { get; }

    public AskWindow(Meeting.Guest guest, Action<bool> decide)
    {
        (_decide, Code) = (decide, guest.Code!);
        Title = "LanDrop";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowActivated = false; // um Enter dado em outro programa nao pode aceitar
        var icon = new Image { Width = 44, Height = 44, Margin = new(0, 0, 14, 0) };
        icon.SetResourceReference(Image.SourceProperty, guest.Kind == "tablet" ? "Icon.tablet" : "Icon.phone");
        var title = Ui.Text(18, bold: true);
        title.Text = guest.Kind == "tablet" ? Tr("Conectar este tablet?") : Tr("Conectar este celular?");
        var name = Ui.Text(13, dim: true);
        name.Text = guest.Name;
        var head = new DockPanel { Children = { icon, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, name } } } };
        var code = Ui.Text(40, bold: true);
        code.Text = guest.Code![..3] + " " + guest.Code[3..];
        code.HorizontalAlignment = HorizontalAlignment.Center;
        code.Margin = new(0, 14, 0, 10);
        System.Windows.Automation.AutomationProperties.SetName(code, Tr("Código {0}", string.Join(' ', guest.Code.ToCharArray())));
        _note.Text = Tr("Só conecte se o celular mostrar este mesmo número.");
        _note.TextWrapping = TextWrapping.Wrap;
        _note.TextAlignment = TextAlignment.Center;
        var no = Ui.Button(Tr("Recusar"), Tr("Recusar"), () => Answer(false));
        var yes = Ui.Button(Tr("Conectar"), Tr("Conectar"), () => Answer(true));
        yes.SetResourceReference(BackgroundProperty, "Accent");
        yes.Foreground = System.Windows.Media.Brushes.White;
        yes.Margin = new(8, 0, 0, 0);
        _buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 18, 0, 0), Children = { no, yes } };
        Ui.Surface(this, new StackPanel { Width = 290, Children = { head, code, _note, _buttons } }, 22);
        MouseLeftButtonDown += (_, _) => DragMove();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Closed += (_, _) => { if (!_decided) { _decided = true; _decide(false); } };
    }

    internal void Answer(bool yes)
    {
        _decided = true;
        _note.Text = Tr("Agora confirme no celular.");
        _buttons.Visibility = Visibility.Collapsed;
        _decide(yes);
        if (!yes) Close();
    }

    /// <summary>O encontro acabou, por aqui ou pelo celular.</summary>
    public async void End(bool joined)
    {
        _decided = true;
        _buttons.Visibility = Visibility.Collapsed;
        _note.Text = joined ? Tr("Conectado") : Tr("O celular desistiu ou o tempo acabou.");
        _note.SetResourceReference(TextBlock.ForegroundProperty, joined ? "Good" : "Fg");
        await Task.Delay(1800);
        Close();
    }
}
