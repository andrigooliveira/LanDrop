using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace LanDrop;

/// <summary>O QR code que liga o celular a este PC.</summary>
public sealed class PairWindow : Window
{
    readonly Server _server;
    readonly System.Windows.Shapes.Path _code = new() { Fill = Brushes.Black, Width = 216, Height = 216, Stretch = Stretch.Fill };
    readonly TextBlock _place = Ui.Text(12, dim: true), _state = Ui.Text(13);

    public PairWindow(Server server, Pairing pairing)
    {
        _server = server;
        Title = "LanDrop";
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var title = Ui.Text(18, bold: true);
        title.Text = Tr("Conecte seu celular");
        var how = Ui.Text(13, dim: true);
        how.Text = Tr("Aponte a câmera para o código. Ou, no app, toque em Procurar PCs. Os dois precisam estar no mesmo Wi-Fi.");
        how.TextWrapping = _state.TextWrapping = TextWrapping.Wrap;
        how.Margin = new(0, 4, 0, 16);
        _state.Margin = new(0, 12, 0, 16);
        _place.Margin = new(0, 12, 0, 0);
        _place.HorizontalAlignment = HorizontalAlignment.Center;
        var renew = Ui.Button(Tr("Trocar código"), Tr("Trocar código e desconectar os celulares"), () =>
        {
            pairing.Renew();
            _state.SetResourceReference(TextBlock.ForegroundProperty, "Fg");
            _state.Text = Tr("Código novo. Os celulares conectados antes precisam ler de novo.");
        });
        var close = Ui.Button(Tr("Fechar"), Tr("Fechar"), Close);
        close.Margin = new(8, 0, 0, 0);
        var panel = new StackPanel
        {
            Width = 264,
            Children =
            {
                title, how,
                new Border { Background = Brushes.White, CornerRadius = new(14), Padding = new(24), Child = _code },
                _place, _state,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { renew, close } }
            }
        };
        Ui.Surface(this, panel, 22);
        _state.Text = Tr("Se o Windows perguntar, permita o acesso à rede.");
        Draw();
        MouseLeftButtonDown += (_, _) => DragMove();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        NetworkChange.NetworkAddressChanged += Moved;
        pairing.Renewed += Draw;
        Closed += (_, _) => { NetworkChange.NetworkAddressChanged -= Moved; pairing.Renewed -= Draw; };
    }

    void Moved(object? s, EventArgs e) => Dispatcher.BeginInvoke(Draw);

    public void Connected()
    {
        _state.SetResourceReference(TextBlock.ForegroundProperty, "Good");
        _state.Text = Tr("Celular conectado. Pode fechar esta janela.");
    }

    void Draw()
    {
        var m = Qr.Encode(_server.Link);
        var shape = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var g = shape.Open())
            for (var y = 0; y < m.GetLength(0); y++)
                for (var x = 0; x < m.GetLength(1); x++)
                    if (m[y, x])
                    {
                        g.BeginFigure(new(x, y), true, true);
                        g.PolyLineTo([new(x + 1, y), new(x + 1, y + 1), new(x, y + 1)], false, false);
                    }
        shape.Freeze();
        _code.Data = shape;
        RenderOptions.SetEdgeMode(_code, EdgeMode.Aliased);
        _place.Text = _server.Place;
    }
}
