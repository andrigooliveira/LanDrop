using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace LanDrop;

/// <summary>A tela do clique no icone: dispositivos, arquivos recentes e o caminho para os ajustes.</summary>
public sealed class HomeWindow : Window
{
    readonly Devices _devices;
    readonly Outbox _outbox;
    readonly Recent _recent;
    readonly Action<string?> _send;
    readonly StackPanel _phones = new(), _files = new();
    readonly TextBlock _empty = Ui.Text(12, dim: true);
    readonly Button _clear;
    readonly ScrollViewer _scroll;
    readonly Dictionary<string, BitmapSource?> _thumbs = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _lost = new(StringComparer.OrdinalIgnoreCase);
    // Os minutos de cada linha envelhecem.
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(30) };
    readonly RadioButton _received, _sent;
    bool _late, _over;

    internal bool Sent { get => _sent.IsChecked == true; set => (value ? _sent : _received).IsChecked = true; }

    /// <param name="stay">So no modo de teste: nao some quando a pessoa clica fora.</param>
    public HomeWindow(Devices devices, Outbox outbox, Recent recent, Inbox inbox, Action pair, Action<string?> send, Action settings, bool stay)
    {
        (_devices, _outbox, _recent, _send) = (devices, outbox, recent, send);
        Title = "LanDrop";
        ShowInTaskbar = false;
        Topmost = true;
        var title = Ui.Text(18, bold: true);
        title.Text = "LanDrop";
        title.VerticalAlignment = VerticalAlignment.Center;
        var close = Ui.Button("\uE8BB", Tr("Fechar"), Close, round: true);
        DockPanel.SetDock(close, Dock.Right);

        var add = Ui.Button(Tr("Adicionar"), Tr("Adicionar dispositivo"), () => Go(pair));
        var phones = new ScrollViewer { Content = _phones, MaxHeight = 156, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        (_received, _sent) = (Segment(Tr("Recebidos")), Segment(Tr("Enviados")));
        _received.IsChecked = true;
        _received.Checked += (_, _) => Switch();
        _sent.Checked += (_, _) => Switch();
        var track = new Border { CornerRadius = new(8), Padding = new(2), HorizontalAlignment = HorizontalAlignment.Left, Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _received, _sent } } };
        track.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
        _clear = Ui.Button(Tr("Limpar"), Tr("Limpar esta lista, sem apagar os arquivos"), () => _recent.Clear(Sent));
        _clear.ToolTip = Tr("Limpa só a lista. Os arquivos ficam onde estão.");
        DockPanel.SetDock(_clear, Dock.Right);
        _clear.VerticalAlignment = VerticalAlignment.Center;
        // Altura fixa: trocar de lado nao faz a janela pular.
        _scroll = new() { Content = _files, Focusable = false, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        (_empty.TextWrapping, _empty.TextAlignment, _empty.VerticalAlignment, _empty.Margin) = (TextWrapping.Wrap, TextAlignment.Center, VerticalAlignment.Center, new(24, 0, 24, 0));

        var folder = Ui.Button(Tr("Abrir pasta"), Tr("Abrir a pasta dos recebidos"), () => Go(() => { Directory.CreateDirectory(inbox.Folder); Shell.Open(inbox.Folder); }));
        var gear = new Image { Width = 16, Height = 16, Margin = new(0, 0, 6, 0) };
        gear.SetResourceReference(Image.SourceProperty, "Icon.gear");
        var adjust = Ui.Button(new StackPanel { Orientation = Orientation.Horizontal, Children = { gear, new TextBlock { Text = Tr("Configurações"), VerticalAlignment = VerticalAlignment.Center } } }, Tr("Configurações"), () => Go(settings));
        DockPanel.SetDock(adjust, Dock.Right);

        Ui.Surface(this, new StackPanel
        {
            Width = 340,
            Children =
            {
                new DockPanel { Children = { close, title } },
                Heading(Tr("Dispositivos"), add), phones,
                Heading(Tr("Arquivos recentes"), null),
                new DockPanel { Margin = new(0, 0, 0, 8), Children = { _clear, track } },
                new Grid { Height = 236, Children = { _scroll, _empty } },
                new DockPanel { Margin = new(0, 14, 0, 0), LastChildFill = false, Children = { adjust, folder } }
            }
        }, 20);

        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        SizeChanged += (_, _) => Place();
        SourceInitialized += (_, _) => _at = Forms.Cursor.Position;
        Closing += (_, _) => _over = true;
        Deactivated += (_, _) => { if (!stay && !_over) Close(); };
        _clock.Tick += (_, _) => Draw();
        _clock.Start();
        devices.Changed += Later;
        outbox.Changed += Later;
        recent.Changed += Later;
        Closed += (_, _) => { _clock.Stop(); devices.Changed -= Later; outbox.Changed -= Later; recent.Changed -= Later; };
        Draw();
    }

    System.Drawing.Point _at;

    /// <summary>Junto do mouse, que acabou de clicar no icone, sem sair da tela.</summary>
    void Place()
    {
        if (PresentationSource.FromVisual(this)?.CompositionTarget is not { } target) return;
        var area = Forms.Screen.FromPoint(_at).WorkingArea;
        var k = target.TransformFromDevice;
        var (at, from, to) = (k.Transform(new Point(_at.X, _at.Y)), k.Transform(new Point(area.Left, area.Top)), k.Transform(new Point(area.Right, area.Bottom)));
        const double gap = 12;
        double w = ActualWidth - Ui.Halo.Left - Ui.Halo.Right, h = ActualHeight - Ui.Halo.Top - Ui.Halo.Bottom;
        Left = Math.Max(from.X + gap, Math.Min(at.X - w / 2, to.X - gap - w)) - Ui.Halo.Left;
        Top = Math.Max(from.Y + gap, Math.Min(at.Y - h - gap, to.Y - gap - h)) - Ui.Halo.Top;
    }

    /// <summary>Abre outra coisa e sai da frente.</summary>
    void Go(Action what) { Close(); what(); }

    static RadioButton Segment(string text)
    {
        var b = new RadioButton { Content = text, GroupName = "lado" };
        b.SetResourceReference(StyleProperty, "Segment");
        return b;
    }

    static DockPanel Heading(string text, Button? side)
    {
        var t = Ui.Text(12, dim: true, bold: true);
        (t.Text, t.VerticalAlignment) = (text, VerticalAlignment.Center);
        var row = new DockPanel { Margin = new(0, 16, 0, 8) };
        if (side is not null) { DockPanel.SetDock(side, Dock.Right); row.Children.Add(side); }
        row.Children.Add(t);
        return row;
    }

    void Switch() { _scroll.ScrollToTop(); Draw(); }

    // O progresso avisa muitas vezes: junta tudo em um desenho so.
    void Later() => Dispatcher.BeginInvoke(() =>
    {
        if (_late) return;
        _late = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _late = false; Draw(); });
    });

    void Draw()
    {
        if (_over) return;
        var focused = (Keyboard.FocusedElement as FrameworkElement)?.Tag as string;
        Button Row(string tag, string name, FrameworkElement picture, string text, string note, bool good, Action click)
        {
            var (top, under) = (Ui.Text(13), Ui.Text(12, dim: true));
            (top.Text, under.Text) = (text, note);
            if (good) under.SetResourceReference(TextBlock.ForegroundProperty, "Good");
            picture.Margin = new(0, 0, 12, 0);
            var row = new Button { Tag = tag, Content = new DockPanel { Children = { picture, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { top, under } } } } };
            row.SetResourceReference(StyleProperty, "RowButton");
            AutomationProperties.SetName(row, name);
            row.Click += (_, _) => click();
            return row;
        }

        _phones.Children.Clear();
        foreach (var d in _devices.All)
        {
            var icon = new Image { Width = 26, Height = 26 };
            icon.SetResourceReference(Image.SourceProperty, d.Kind == "tablet" ? "Icon.tablet" : "Icon.phone");
            var open = _outbox.Listening(d.Id);
            var row = Row(d.Id, Tr("Enviar para {0}", d.Name), icon, d.Name, open ? Tr("App aberto") : Tr("App fechado"), open, () => Go(() => _send(d.Id)));
            row.ToolTip = Tr("Enviar arquivos");
            _phones.Children.Add(row);
        }

        _files.Children.Clear();
        var sent = Sent;
        // Os que ainda estao a caminho vem antes.
        if (sent)
            foreach (var p in _outbox.All.Where(p => p.State != ParcelState.Done).Reverse())
            {
                var to = _devices.All.Find(d => d.Id == p.Device)?.Name;
                _files.Children.Add(Row(p.Id, p.Name, Picture(p.Path), p.Name, p.State switch { ParcelState.Waiting => Tr("Na fila para {0}", to), ParcelState.Sending => Tr("Enviando {0}", p.Part.ToString("P0")), _ => Tr("Não deu certo") }, false, () => Go(() => _send(p.Device))));
            }
        var list = _recent.List(sent);
        foreach (var f in list)
        {
            var name = System.IO.Path.GetFileName(f.Path);
            var picture = Picture(f.Path);
            var lost = _lost.Contains(f.Path);
            var who = f.With is null ? Tr("Pela página") : sent ? Tr("Para {0}", f.With) : Tr("De {0}", f.With);
            var row = Row((sent ? ">" : "<") + f.With + f.Path, name, picture, name, lost ? Tr("Movido ou apagado") : $"{who} · {When(f.When)}", false, () => Open(f.Path));
            row.ToolTip = $"{name}\n{Card.Size(f.Size)} · {who}";
            row.IsEnabled = !lost;
            if (lost) { _files.Children.Add(row); continue; }
            var show = Ui.Button("\uE838", Tr("Ver na pasta"), () => Go(() => { if (File.Exists(f.Path)) Shell.Reveal(f.Path); }), round: true);
            show.FontSize = 14;
            AutomationProperties.SetName(show, Tr("Ver na pasta: {0}", name));
            (show.HorizontalAlignment, show.Margin) = (HorizontalAlignment.Right, new(0, 0, 10, 0));
            _files.Children.Add(new Grid { Children = { row, show } });
            ((FrameworkElement)row.Content).Margin = new(0, 0, 34, 0);
        }
        _clear.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Hidden;
        _empty.Visibility = _files.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _empty.Text = sent ? Tr("Nada enviado ainda. Clique em um dispositivo para enviar arquivos.") : Tr("Nada recebido ainda. No celular, toque em Compartilhar e escolha LanDrop.");
        if (focused is not null)
            foreach (var b in _phones.Children.Cast<UIElement>().Concat(_files.Children.Cast<UIElement>()).Select(c => c as Button ?? (Button)((Grid)c).Children[0]))
                if (b.Tag as string == focused) { b.Focus(); break; }
    }

    /// <summary>A miniatura vem depois, de outra thread: um disco lento nao trava a janela.</summary>
    Border Picture(string path)
    {
        var box = new Border { Width = 34, Height = 34, CornerRadius = new(8) };
        if (_thumbs.TryGetValue(path, out var known))
        {
            if (known is not null) box.Background = new ImageBrush(known) { Stretch = Stretch.UniformToFill };
            else Blank(box);
            return box;
        }
        Blank(box);
        _thumbs[path] = null;
        Task.Run(() => File.Exists(path) ? (true, Shell.Thumbnail(path, 96)) : (false, null)).ContinueWith(t => Dispatcher.BeginInvoke(() =>
        {
            if (t.Status != TaskStatus.RanToCompletion) return;
            var (there, image) = t.Result;
            _thumbs[path] = image;
            if (!there) _lost.Add(path);
            Later();
        }));
        return box;
    }

    static void Blank(Border box)
    {
        box.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        var glyph = new TextBlock { Text = "\uE8A5", FontFamily = new("Segoe Fluent Icons"), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        glyph.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        box.Child = glyph;
    }

    /// <summary>A mesma regra do cartao: abre o que nao executa nada; o resto, mostra na pasta.</summary>
    void Open(string path)
    {
        if (!File.Exists(path)) { _lost.Add(path); Draw(); return; }
        Go(() =>
        {
            if (Shell.CanOpen(path))
                try { Shell.Open(path); return; }
                catch (System.ComponentModel.Win32Exception) { } // o programa nao abriu
            Shell.Reveal(path);
        });
    }

    static string When(DateTime utc)
    {
        var (t, ago) = (utc.ToLocalTime(), DateTime.UtcNow - utc);
        return ago.TotalMinutes < 1 ? Tr("agora") : ago.TotalMinutes < 60 ? Tr("há {0} min", (int)ago.TotalMinutes) : t.Date == DateTime.Today ? Tr("hoje às {0}", t.ToString("t"))
            : t.Date == DateTime.Today.AddDays(-1) ? Tr("ontem às {0}", t.ToString("t")) : t.ToString("d");
    }
}
