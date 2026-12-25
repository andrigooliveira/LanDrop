using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LanDrop;

/// <summary>O cartao no canto: mostra o que chega, deixa arrastar e some sozinho. O que chega junto fica junto.</summary>
public sealed class Card : Window, IArrivals
{
    const double Pic = 60, Ring = 3, Side = Pic + 12;

    readonly bool _clipboard;
    readonly Border _back, _frame;
    readonly GlassPane _glass;
    readonly Border _pic = new() { Width = Pic, Height = Pic, CornerRadius = new(14) };
    readonly TextBlock _glyph = new() { FontFamily = new("Segoe Fluent Icons"), FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly Rectangle _ring = new() { Width = Side, Height = Side, RadiusX = 18, RadiusY = 18, StrokeThickness = Ring };
    readonly TextBlock _title = Ui.Text(14, bold: true), _note = Ui.Text(12, dim: true);
    readonly Button _action;
    readonly TranslateTransform _slide = new();
    readonly DispatcherTimer _leave = new() { Interval = TimeSpan.FromSeconds(10) };
    readonly List<string> _files = [];
    long _bytes; // soma do que esta no cartao
    int _running, _visit;
    double _part;
    string? _link, _text;
    Point? _press;
    bool _dragging, _leaving, _sample;

    public event Action? Greeted;

    /// <summary>Nada chegando nem na tela.</summary>
    public bool Idle => _running == 0 && !IsVisible;

    public Card(Inbox inbox, bool clipboard)
    {
        _clipboard = clipboard;
        Title = "LanDrop";
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        _pic.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        _pic.Child = _glyph;
        _glyph.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
        _ring.SetResourceReference(Shape.StrokeProperty, "Accent");

        _action = Ui.Button(Tr("Ver na pasta"), Tr("Ver na pasta"), () =>
        {
            if (_link is { } l) Shell.Open(l);
            else if (_text is { } t) { if (!Copy(t)) { _note.Text = Tr("Outro programa está usando a área de transferência"); return; } }
            else if (_files.LastOrDefault() is { } f && File.Exists(f)) Shell.Reveal(f);
            else Shell.Open(inbox.Folder);
            Leave();
        });
        _action.HorizontalAlignment = HorizontalAlignment.Left;
        _action.Margin = new(0, 7, 0, 0);
        var words = new StackPanel { Width = 190, Margin = new(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Children = { _title, _note, _action } };
        var close = Ui.Button("\uE8BB", Tr("Fechar"), Leave, round: true);
        close.VerticalAlignment = VerticalAlignment.Top;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Background = Brushes.Transparent, Children = { new Grid { Width = Side, Height = Side, Children = { _ring, _pic } }, words, close } };
        (_back, _glass, _frame) = Ui.Surface(this, row, 12);
        Dress();
        Settings.Changed += _ => Dress();
        ((FrameworkElement)Content).RenderTransform = _slide;

        row.MouseLeftButtonDown += (_, e) => _press = e.GetPosition(this);
        row.MouseLeftButtonUp += (_, _) =>
        {
            var click = _press is not null; // arrastar limpa isto antes
            _press = null;
            if (click) Click();
        };
        row.MouseMove += (_, e) => Drag(e);
        MouseEnter += (_, _) => _leave.Stop();
        MouseLeave += (_, _) => Rest();
        _leave.Tick += (_, _) => Leave();
        SourceInitialized += (_, _) => Shell.Quiet(this);
        SizeChanged += (_, _) => Corner();
    }

    /// <summary>O arquivo que um clique abre, ou null: so quando veio um, chegou inteiro e o Windows sabe abrir sem executar nada.</summary>
    public string? Openable => _running == 0 && _link is null && _text is null && _files is [var one] && File.Exists(one) && Shell.CanOpen(one) ? one : null;

    /// <summary>Clicar no cartao: abre o arquivo unico; nos outros casos, mostra na pasta.</summary>
    internal void Click()
    {
        if (_running > 0 || _link is not null || _text is not null || _files.LastOrDefault() is not { } last || !File.Exists(last)) return;
        if (Openable is { } file)
            try { Shell.Open(file); Leave(); return; }
            catch (System.ComponentModel.Win32Exception) { } // o programa nao abriu
        Shell.Reveal(last);
        Leave();
    }

    /// <summary>Aplica o que a pessoa escolheu nos Ajustes.</summary>
    void Dress()
    {
        var s = Settings.Current;
        _back.CornerRadius = _frame.CornerRadius = new(s.Rounding);
        _glass.Corner = s.Rounding;
        _back.Opacity = GlassPane.Active ? 1 : s.Opacity;
        // O quadro da miniatura acompanha os cantos do cartao.
        _ring.RadiusX = _ring.RadiusY = Math.Clamp(s.Rounding, 6, 24);
        _pic.CornerRadius = new(Math.Max(3, _ring.RadiusX - 5));
        ((FrameworkElement)Content).LayoutTransform = new ScaleTransform(s.Scale, s.Scale);
        if (s.Seconds > 0) _leave.Interval = TimeSpan.FromSeconds(s.Seconds);
        Turn(_part);
        if (IsVisible) { UpdateLayout(); Corner(); }
    }

    /// <summary>Um cartao de mentira para os Ajustes. Nunca passa por cima de um de verdade.</summary>
    public void Sample()
    {
        if (IsVisible && !_leaving && !_sample) return;
        Come();
        _sample = true;
        Face("\uEB9F", Tr("foto.jpg"), Tr("É assim que ele aparece"));
        Turn(1);
        Rest();
    }

    // Chamados pelo servidor, de outras threads.
    void IArrivals.Hello() => Dispatcher.BeginInvoke(() => Greeted?.Invoke());

    IArrival IArrivals.Begin(string name, long size)
    {
        Dispatcher.BeginInvoke(() =>
        {
            Come();
            _running++;
            _link = _text = null;
            Face("\uE896", name, Tr("Recebendo…"));
            Turn(0);
        });
        return new Arrival(this, name, size);
    }

    void IArrivals.Text(string text) => Dispatcher.BeginInvoke(() =>
    {
        Come();
        _link = Uri.TryCreate(text, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) ? u.AbsoluteUri : null;
        _text = text;
        var note = !Settings.Current.CopyText ? Tr("Chegou do celular") : !_clipboard || Copy(text) ? Tr("Copiado. É só colar") : Tr("Não deu para copiar. Tente pelo botão");
        Face(_link is null ? "\uE8C8" : "\uE71B", text.ReplaceLineEndings(" "), note);
        Chime();
        _action.Content = _link is null ? Tr("Copiar") : Tr("Abrir link");
        _action.Visibility = Visibility.Visible;
        if (_running == 0) { Turn(1); Rest(); }
    });

    sealed class Arrival(Card card, string name, long size) : IArrival
    {
        public void Progress(double part) => card.Dispatcher.BeginInvoke(() => card.Turn(part));

        public void Done(string path)
        {
            var thumb = Shell.Thumbnail(path, 256);
            card.Dispatcher.BeginInvoke(() =>
            {
                card._running--;
                card._link = card._text = null;
                card._files.Add(path);
                card._bytes += size;
                var n = card._files.Count;
                card.Face("\uE8A5", n == 1 ? System.IO.Path.GetFileName(path) : Tr("{0} arquivos", n), $"{Size(card._bytes)} · {(card.Openable is null ? Tr("arraste para onde quiser") : Tr("clique ou arraste"))}", thumb);
                card.Cursor = card.Openable is null ? null : Cursors.Hand;
                card.Turn(1);
                if (card._running == 0) Chime();
                card.Rest();
            });
        }

        public void Failed() => card.Dispatcher.BeginInvoke(() =>
        {
            card._running--;
            card.Face("\uE783", name, Tr("O envio foi interrompido"));
            card.Turn(0);
            card.Rest();
        });
    }

    void Face(string glyph, string title, string note, ImageSource? image = null)
    {
        _glyph.Text = glyph;
        _glyph.Visibility = image is null ? Visibility.Visible : Visibility.Hidden;
        if (image is null) _pic.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        else _pic.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        (_title.Text, _note.Text) = (title, note);
        _action.Content = Tr("Ver na pasta");
        _action.Visibility = _files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    static System.Media.SoundPlayer? _chime;

    static void Chime()
    {
        if (!Settings.Current.Sound) return;
        // Sem aparelho de som, o cartao aparece do mesmo jeito.
        try { (_chime ??= new(typeof(Card).Assembly.GetManifestResourceStream("chegou.wav")!)).Play(); }
        catch (InvalidOperationException) { }
    }

    void Turn(double part)
    {
        _part = part;
        var around = (4 * (Side - Ring) - 8 * _ring.RadiusX + 2 * Math.PI * _ring.RadiusX) / Ring; // volta do anel, em espessuras
        _ring.StrokeDashArray = [around * Math.Clamp(part, 0, 1), around * 2];
        _ring.Opacity = part <= 0 ? 0 : 1;
    }

    static bool Copy(string text)
    {
        try { Clipboard.SetDataObject(text, true); return true; }
        catch (COMException) { return false; } // outro programa esta com a area de transferencia
    }

    internal static string Size(long b) => b < 1 << 20 ? $"{Math.Max(1, b >> 10)} KB" : b < 1 << 30 ? $"{b / 1048576.0:0.#} MB" : $"{b / 1073741824.0:0.##} GB";

    void Drag(MouseEventArgs e)
    {
        if (_press is not { } from || e.LeftButton != MouseButtonState.Pressed || _dragging) return;
        var d = e.GetPosition(this) - from;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _press = null;
        var files = _files.Where(File.Exists).ToArray();
        if (files.Length == 0) return;
        _dragging = true;
        var result = DragDropEffects.None;
        try { result = DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy); }
        finally { _dragging = false; }
        if (result != DragDropEffects.None && _running == 0) Leave(); else Rest();
    }

    void Come()
    {
        _leave.Stop();
        if (IsVisible && !_leaving) { _sample = false; return; }
        _visit++;
        _leaving = _sample = false;
        Cursor = null;
        _files.Clear();
        _bytes = 0;
        Show();
        Corner();
        Move(0, 1, 340, new CubicEase(), null, from: Away);
    }

    void Rest()
    {
        _leave.Stop();
        if (_running == 0 && !IsMouseOver && !_dragging && Settings.Current.Seconds > 0) _leave.Start();
    }

    internal void Leave()
    {
        _leave.Stop();
        if (!IsVisible || _leaving) return;
        _leaving = true;
        var visit = _visit;
        Move(Away, 0, 220, new CubicEase { EasingMode = EasingMode.EaseIn }, () => { if (_leaving && visit == _visit) { Hide(); _leaving = false; } });
    }

    void Move(double x, double opacity, int ms, IEasingFunction ease, Action? then, double? from = null)
    {
        var time = TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? ms : 1);
        var fade = new DoubleAnimation(opacity, time);
        if (from is not null) fade.From = 0;
        if (then is not null) fade.Completed += (_, _) => then();
        _slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation { From = from, To = x, Duration = time, EasingFunction = ease });
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Entra e sai pela borda mais proxima.</summary>
    static double Away => Settings.Current.Corner is ScreenCorner.TopLeft or ScreenCorner.BottomLeft ? -60 : 60;

    void Corner()
    {
        var area = SystemParameters.WorkArea;
        var (at, k) = (Settings.Current.Corner, Settings.Current.Scale); // a sombra cresce junto
        Left = at is ScreenCorner.TopLeft or ScreenCorner.BottomLeft ? area.Left - Ui.Halo.Left * k + 16 : area.Right - ActualWidth + Ui.Halo.Right * k - 16;
        Top = at is ScreenCorner.TopLeft or ScreenCorner.TopRight ? area.Top - Ui.Halo.Top * k + 16 : area.Bottom - ActualHeight + Ui.Halo.Bottom * k - 16;
    }
}
