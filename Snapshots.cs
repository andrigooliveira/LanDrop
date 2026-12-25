using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LanDrop;

/// <summary>So no modo de teste: mexe nos ajustes e fotografa as janelas sem precisar capturar a tela.</summary>
static class Snapshots
{
    public static void Map(WebApplication web, Application app, Card card, Func<PairWindow?> pair, Func<SettingsWindow> settings, Func<ContextMenu> menu, Func<AskWindow?> ask, Func<SendWindow> send, Func<HomeWindow?> home)
    {
        web.MapGet("/teste/cartao", () => app.Dispatcher.Invoke(() => Take(card)));
        web.MapGet("/teste/qr", () => app.Dispatcher.Invoke(() => Take(pair())));
        web.MapGet("/teste/ajustes/{tab:int}", (int tab) =>
        {
            var w = app.Dispatcher.Invoke(() => { var s = settings(); s.Tabs.SelectedIndex = tab; return s; });
            return app.Dispatcher.Invoke(() => Take(w), DispatcherPriority.ApplicationIdle);
        });
        web.MapGet("/teste/menu", () =>
        {
            app.Dispatcher.Invoke(() => menu().IsOpen = true);
            return app.Dispatcher.Invoke(() => { var r = Take(menu()); menu().IsOpen = false; return r; }, DispatcherPriority.ApplicationIdle);
        });
        web.MapGet("/teste/amostra", () => app.Dispatcher.Invoke(card.Sample));
        // Muda um ajuste pelo nome, com o mesmo texto que vai no settings.json.
        web.MapGet("/teste/mudar/{name}/{value}", (string name, string value) => app.Dispatcher.Invoke(() =>
        {
            var p = typeof(Settings).GetProperty(name)!;
            p.SetValue(Settings.Current, System.ComponentModel.TypeDescriptor.GetConverter(p.PropertyType).ConvertFromInvariantString(value));
        }));
        web.MapGet("/teste/clique", () => app.Dispatcher.Invoke(() => card.Openable is { } f ? "abre " + Path.GetFileName(f) : "mostra na pasta"));
        web.MapGet("/teste/clicar", () => app.Dispatcher.Invoke(card.Click));
        web.MapGet("/teste/fechar", () => app.Dispatcher.Invoke(card.Leave));
        // Sem dispositivos, o clique mostra o QR code e nao ha o que fotografar aqui.
        web.MapGet("/teste/inicio/{sent:bool}", async (bool sent) =>
        {
            var w = app.Dispatcher.Invoke(() => { var h = home(); if (h is not null) h.Sent = sent; return h; });
            await Task.Delay(500); // as miniaturas chegam depois
            return app.Dispatcher.Invoke(() => Take(w), DispatcherPriority.ApplicationIdle);
        });
        web.MapGet("/teste/enviar", () => app.Dispatcher.Invoke(() => Take(send())));
        web.MapPost("/teste/enviar", async (HttpContext c) => { var f = await new StreamReader(c.Request.Body).ReadToEndAsync(); app.Dispatcher.Invoke(() => send().Send(f.Split('\n'))); });
        web.MapGet("/teste/codigo", () => app.Dispatcher.Invoke(() => ask()?.Code ?? "nenhum"));
        web.MapGet("/teste/escolher/{id}", (string id) => app.Dispatcher.Invoke(() => { send().Chosen = id; }));
        web.MapGet("/teste/pedido", () => app.Dispatcher.Invoke(() => Take(ask())));
        web.MapGet("/teste/responder/{yes:bool}", (bool yes) => app.Dispatcher.Invoke(() => ask()!.Answer(yes)));
        web.MapGet("/teste/lugar", () => app.Dispatcher.Invoke(() => $"{card.Left:0},{card.Top:0} {card.ActualWidth:0}x{card.ActualHeight:0} area {SystemParameters.WorkArea}"));
    }

    static IResult Take(FrameworkElement? e)
    {
        if (e is not { IsVisible: true }) return Results.NotFound();
        var image = new RenderTargetBitmap((int)(e.ActualWidth * 1.5), (int)(e.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        image.Render(e);
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        var to = new MemoryStream();
        png.Save(to);
        return Results.Bytes(to.ToArray(), "image/png");
    }
}
