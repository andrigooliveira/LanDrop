using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace LanDrop;

/// <summary>O icone perto do relogio, unica coisa que fica a vista. O menu e o mesmo do MacBar.</summary>
sealed class Tray : IDisposable
{
    readonly Forms.NotifyIcon _icon;
    readonly ContextMenu _menu = new() { Placement = PlacementMode.MousePoint };

    public ContextMenu Menu => _menu;

    public Tray(Action home, Action pair, Action send, Action settings, Inbox inbox, Action quit)
    {
        // So aparece para quem desligou a atualizacao sozinha.
        var update = Add(Tr("Atualizar"), "restart", settings);
        update.Visibility = System.Windows.Visibility.Collapsed;
        Updater.Found += () =>
        {
            update.Header = Tr("Atualizar para {0}", Updater.Available!.Version);
            update.Visibility = Settings.Current.AutoUpdate ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
        };
        Add(Tr("Conectar celular"), "wifi", pair);
        Add(Tr("Enviar para o celular…"), "phone", send);
        Add(Tr("Abrir pasta"), "folder", () => { Directory.CreateDirectory(inbox.Folder); Shell.Open(inbox.Folder); });
        Add(Tr("Ajustes…"), "gear", settings);
        _menu.Items.Add(new Separator());
        Add(Tr("Sair"), "power", quit);

        using var file = typeof(Tray).Assembly.GetManifestResourceStream("logo.ico")!;
        _icon = new() { Icon = new System.Drawing.Icon(file, Forms.SystemInformation.SmallIconSize), Text = "LanDrop", Visible = true };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) home();
            else if (e.Button == Forms.MouseButtons.Right) Open();
        };
    }

    void Open()
    {
        _menu.IsOpen = true;
        // Sem o foco, clicar fora nao fecharia o menu.
        if (System.Windows.PresentationSource.FromVisual(_menu) is HwndSource s) SetForegroundWindow(s.Handle);
    }

    MenuItem Add(string text, string icon, Action click)
    {
        var picture = new Image { Width = 18, Height = 18 };
        picture.SetResourceReference(Image.SourceProperty, "Icon." + icon);
        var item = new MenuItem { Header = text, Icon = picture };
        item.Click += (_, _) => click();
        _menu.Items.Add(item);
        return item;
    }

    public void Dispose() { _icon.Visible = false; _icon.Dispose(); }

    [DllImport("user32")] static extern bool SetForegroundWindow(nint h);
}
