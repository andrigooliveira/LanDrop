using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace LanDrop;

/// <summary>Do PC para o celular: escolhe o aparelho, solta os arquivos e acompanha.</summary>
public sealed class SendWindow : Window
{
    readonly Devices _devices;
    readonly Outbox _outbox;
    readonly StackPanel _phones = new(), _parcels = new(), _some = new();
    readonly StackPanel _none = new();
    readonly TextBlock _hint = Ui.Text(12, dim: true);
    readonly ScrollViewer _scroll;
    bool _late;

    public string? Chosen { get; internal set; }

    public SendWindow(Devices devices, Outbox outbox, Action pair, string? chosen)
    {
        (_devices, _outbox, Chosen) = (devices, outbox, chosen);
        Title = "LanDrop";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowDrop = true;
        var title = Ui.Text(18, bold: true);
        title.Text = Tr("Enviar para o celular");
        title.Margin = new(0, 0, 0, 12);

        var outline = new Rectangle { RadiusX = 14, RadiusY = 14, StrokeThickness = 1.5, StrokeDashArray = [4, 3] };
        outline.SetResourceReference(Shape.StrokeProperty, "TrackBrush");
        var drop = Ui.Text(13);
        (drop.Text, drop.HorizontalAlignment) = (Tr("Arraste arquivos para cá"), HorizontalAlignment.Center);
        var pick = Ui.Button(Tr("Escolher arquivos…"), Tr("Escolher arquivos"), Pick);
        (pick.HorizontalAlignment, pick.Margin) = (HorizontalAlignment.Center, new(0, 10, 0, 0));
        var zone = new Grid { Margin = new(0, 12, 0, 0), Children = { outline, new StackPanel { Margin = new(16, 20, 16, 20), Children = { drop, pick } } } };
        (_hint.TextWrapping, _hint.Margin) = (TextWrapping.Wrap, new(0, 10, 0, 0));
        _scroll = new() { Content = _parcels, MaxHeight = 190, Margin = new(0, 8, 0, 0), Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _some.Children.Add(_phones);
        _some.Children.Add(zone);
        _some.Children.Add(_hint);
        _some.Children.Add(_scroll);

        var how = Ui.Text(13, dim: true);
        (how.Text, how.TextWrapping) = (Tr("Nenhum celular conhecido ainda. Instale o app no celular e toque em Procurar PCs."), TextWrapping.Wrap);
        var link = Ui.Button(Tr("Mostrar QR code"), Tr("Mostrar QR code"), pair);
        (link.HorizontalAlignment, link.Margin) = (HorizontalAlignment.Left, new(0, 12, 0, 0));
        _none.Children.Add(how);
        _none.Children.Add(link);

        var close = Ui.Button(Tr("Fechar"), Tr("Fechar"), Close);
        (close.HorizontalAlignment, close.Margin) = (HorizontalAlignment.Right, new(0, 16, 0, 0));
        Ui.Surface(this, new StackPanel { Width = 320, Children = { title, _some, _none, close } }, 22);

        MouseLeftButtonDown += (_, _) => DragMove();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        DragOver += (_, e) =>
        {
            e.Effects = Chosen is not null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Send(files); };
        devices.Changed += Later;
        outbox.Changed += Later;
        Closed += (_, _) => { devices.Changed -= Later; outbox.Changed -= Later; };
        Draw();
    }

    // O progresso avisa muitas vezes: junta tudo em um desenho so.
    void Later() => Dispatcher.BeginInvoke(() =>
    {
        if (_late) return;
        _late = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => { _late = false; Draw(); });
    });

    void Pick()
    {
        var d = new OpenFileDialog { Title = Tr("Enviar para o celular"), Multiselect = true };
        if (d.ShowDialog(this) == true) Send(d.FileNames);
    }

    internal void Send(string[] files)
    {
        if (Chosen is null) return;
        var good = files.Where(File.Exists).ToArray();
        if (good.Length > 0) _outbox.Add(Chosen, good);
        if (good.Length < files.Length) { Draw(); _hint.Text = Tr("Pastas não podem ser enviadas. Escolha os arquivos dentro delas."); }
    }

    void Draw()
    {
        var all = _devices.All;
        if (!all.Any(d => d.Id == Chosen)) Chosen = all.FirstOrDefault()?.Id;
        _some.Visibility = all.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _none.Visibility = all.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        var focused = (Keyboard.FocusedElement as FrameworkElement)?.Tag as string;
        _phones.Children.Clear();
        foreach (var d in all.Take(6))
        {
            var icon = new Image { Width = 26, Height = 26, Margin = new(0, 0, 12, 0) };
            icon.SetResourceReference(Image.SourceProperty, d.Kind == "tablet" ? "Icon.tablet" : "Icon.phone");
            var name = Ui.Text(13);
            name.Text = d.Name;
            var state = Ui.Text(12, dim: true);
            var open = _outbox.Listening(d.Id);
            state.Text = open ? Tr("App aberto") : Tr("App fechado");
            if (open) state.SetResourceReference(TextBlock.ForegroundProperty, "Good");
            var row = new RadioButton { GroupName = "aparelho", IsChecked = d.Id == Chosen, Tag = d.Id, Content = new DockPanel { Children = { icon, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, state } } } } };
            row.SetResourceReference(StyleProperty, "ChoiceRow");
            System.Windows.Automation.AutomationProperties.SetName(row, d.Name);
            row.Checked += (_, _) => { Chosen = d.Id; Later(); };
            _phones.Children.Add(row);
            if (focused == d.Id) row.Focus();
        }
        var mine = _outbox.All.Where(p => p.Device == Chosen).Reverse().ToList();
        _hint.Text = Chosen is not null && !_outbox.Listening(Chosen) && mine.Any(p => p.State == ParcelState.Waiting)
            ? Tr("Abra o LanDrop no celular para receber.") : Tr("O celular recebe enquanto o app estiver aberto e guarda em Downloads.");
        _parcels.Children.Clear();
        _scroll.Visibility = mine.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var p in mine)
        {
            var name = Ui.Text(13);
            name.Text = p.Name;
            var state = Ui.Text(12, dim: true);
            state.Text = p.State switch { ParcelState.Waiting => Tr("Na fila"), ParcelState.Sending => Tr("Enviando {0}", p.Part.ToString("P0")), ParcelState.Done => Tr("Chegou no celular"), _ => Tr("Não deu certo") };
            if (p.State == ParcelState.Done) state.SetResourceReference(TextBlock.ForegroundProperty, "Good");
            var busy = p.State is ParcelState.Waiting or ParcelState.Sending;
            var drop = Ui.Button("\uE8BB", busy ? Tr("Cancelar {0}", p.Name) : Tr("Tirar {0} da lista", p.Name), () => _outbox.Remove(p.Id), round: true);
            DockPanel.SetDock(drop, Dock.Right);
            _parcels.Children.Add(new DockPanel { Margin = new(2, 6, 4, 6), Children = { drop, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, state } } } });
        }
    }
}
