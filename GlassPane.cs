using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LanDrop;

/// <summary>
/// Placa de vidro. Fica atras do conteudo e so aparece com Vidro ou Liquid Glass escolhido e o fundo ja visto.
/// O Vidro e a mesma placa sem curva nem brilho: o desfoque do proprio Windows so faz cantos de um tamanho.
/// </summary>
public sealed class GlassPane : FrameworkElement
{
    const int Reach = 48, MaxFailures = 5; // folga em volta para a curva buscar cor; falhas seguidas ate desistir
    static bool _broken; // a captura nao funciona aqui: volta o visual comum
    static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(33), Slow = TimeSpan.FromMilliseconds(100);

    readonly GlassEffect _glass = new();
    readonly DispatcherTimer _tick = new(DispatcherPriority.Render);
    GlassEye? _eye;
    WriteableBitmap? _image;
    RECT _seen, _placed;
    int _failures;
    int _still;

    public double Corner { get; set { field = value; _placed = default; } } = 18;

    /// <summary>O vidro foi escolhido e este computador da conta dele.</summary>
    public static bool Active => Settings.Current.Backdrop != Backdrop.Solid && Supported && !_broken;
    public static bool Liquid => Active && Settings.Current.Backdrop == Backdrop.Liquid;

    public static bool Supported { get; } = GlassDevice.Supported && RenderCapability.IsPixelShaderVersionSupported(3, 0);

    public GlassPane()
    {
        IsHitTestVisible = false;
        _tick.Tick += (_, _) => Follow();
        IsVisibleChanged += (_, _) => Sync();
        Loaded += (_, _) => { Settings.Changed += Sync; Theme.Changed += Sync; Sync(); };
        Unloaded += (_, _) => { Settings.Changed -= Sync; Theme.Changed -= Sync; Stop(); };
        // Fora do meio do layout, onde o WPF nao deixa criar janelas.
        SizeChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Render, Follow);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Effect is not null) dc.DrawRectangle(Brushes.Black, null, new Rect(RenderSize));
    }

    void Sync(string _) => Sync();

    void Sync()
    {
        if (!Active || !IsVisible || !IsLoaded) { _failures = 0; Stop(); return; }
        if (_eye is not null) { _eye.Blur = Settings.Current.PaneBlur; _placed = default; }
        _tick.Interval = Fast;
        _still = 0;
        _tick.Start();
        Follow();
    }

    void Stop()
    {
        _tick.Stop();
        Rest();
        if (Effect is null) return;
        Effect = null;
        _image = null;
        InvalidateVisual();
    }

    void Rest()
    {
        _eye?.Dispose();
        _eye = null;
    }

    /// <summary>Confere onde a placa esta e o que ha atras dela.</summary>
    public void Follow()
    {
        if (!_tick.IsEnabled || _failures >= MaxFailures) return;
        if (PresentationSource.FromVisual(this) is not HwndSource source || ActualWidth < 1 || ActualHeight < 1) return;
        var a = PointToScreen(new Point());
        var b = PointToScreen(new Point(ActualWidth, ActualHeight));
        var pane = new RECT { Left = (int)Math.Round(a.X), Top = (int)Math.Round(a.Y), Right = (int)Math.Round(b.X), Bottom = (int)Math.Round(b.Y) };
        var m = Native.MonitorOf(source.Handle);
        if (!Native.OnScreen(source.Handle) || pane.Bottom <= m.Top || pane.Top >= m.Bottom) { Rest(); return; } // escondida ou fora da tela

        var need = new RECT
        {
            Left = Math.Max(m.Left, pane.Left - Reach), Right = Math.Min(m.Right, pane.Right + Reach),
            Top = Math.Max(m.Top, pane.Top - Reach), Bottom = Math.Min(m.Bottom, pane.Bottom + Reach)
        };
        if (need.Width < 1 || need.Height < 1) { Rest(); return; }
        try
        {
            if (_eye is null) _eye = new GlassEye(need, Show) { Blur = Settings.Current.PaneBlur };
            else
            {
                var r = _eye.Region;
                var fits = r.Left <= need.Left && r.Top <= need.Top && r.Right >= need.Right && r.Bottom >= need.Bottom;
                if (!fits || (r.Width != need.Width || r.Height != need.Height)) _eye.Move(need);
                if (_eye.Look()) _still = 0; else _still++;
                var pace = _still > 30 ? Slow : Fast; // nada anda ha um segundo
                if (_tick.Interval != pace) _tick.Interval = pace;
            }
        }
        catch (Exception) { Miss(); return; }
        if (_eye.Failed) { Miss(); return; }
        if (!pane.Equals(_placed)) Adjust(pane);
    }

    /// <summary>A captura falhou. Tenta de novo no proximo tique; se insistir, volta o visual comum ate reabrir o LanDrop.</summary>
    void Miss()
    {
        Rest();
        if (++_failures < MaxFailures) return;
        _broken = true;
        Theme.Refresh();
    }

    void Show(byte[] pixels, int width, int height, RECT region)
    {
        if (_image is null || _image.PixelWidth != width || _image.PixelHeight != height)
        {
            _image = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
            _glass.Back = new ImageBrush(_image);
        }
        _image.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        if (!region.Equals(_seen)) { _seen = region; Adjust(_placed); }
        _failures = 0;
        if (Effect is not null) return;
        Effect = _glass;
        InvalidateVisual();
    }

    void Adjust(RECT pane)
    {
        _placed = pane;
        if (_seen.Width <= 0 || pane.Width <= 0) return;
        var s = Settings.Current;
        double scale = pane.Width / ActualWidth, w = _seen.Width, h = _seen.Height;
        var corner = Math.Min(Corner * scale, Math.Min(pane.Width, pane.Height) / 2.0);
        _glass.Shape = new(pane.Width, pane.Height, corner, Math.Min((Liquid ? s.GlassBezel : 1) * scale, Math.Min(pane.Width, pane.Height) * 0.45));
        _glass.Map = new((pane.Left - _seen.Left) / w, (pane.Top - _seen.Top) / h, 1 / w, 1 / h);
        _glass.Lens = Liquid ? new(s.GlassDepth, s.GlassDispersion, 0, 0) : default;
        var tint = Theme.IsLight ? Colors.White : Color.FromRgb(0x18, 0x18, 0x1C);
        // Ha texto pequeno por cima: precisa de mais cor para dar leitura.
        _glass.Tint = new(tint.R / 255.0, tint.G / 255.0, tint.B / 255.0, 0.55 + 0.45 * s.GlassTint);
        _glass.Light = Liquid && s.Outline ? new(0.45, 18, 1, 1.2) : new(0, 0, 1, 1.2);
    }
}
