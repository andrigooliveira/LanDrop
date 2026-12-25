using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace LanDrop;

/// <summary>As cores do MacBar, com a cor de destaque que a pessoa escolheu.</summary>
public static class Theme
{
    static readonly (string Key, string Dark, string Light)[] Colors =
    [
        ("Fg", "#FFFFFFFF", "#FF1D1D1F"),
        ("Dim", "#A0FFFFFF", "#A61D1D1F"),
        ("Knob", "#FF1E1E20", "#FFF6F6F6"),
        ("PanelRim", "#48FFFFFF", "#30000000"),
        ("FlyoutBrush", "#FF252527", "#FFEBEBEE"),
        ("CardBrush", "#16FFFFFF", "#B8FFFFFF"),
        ("CardBorder", "#12FFFFFF", "#12000000"),
        ("CircleBrush", "#30FFFFFF", "#1C000000"),
        ("HoverBrush", "#28FFFFFF", "#14000000"),
        ("OpenBrush", "#38FFFFFF", "#22000000"),
        ("LineBrush", "#30FFFFFF", "#22000000"),
        ("TrackBrush", "#40FFFFFF", "#28000000"),
        ("SideBrush", "#0EFFFFFF", "#0D000000"),
        ("Good", "#FF30D158", "#FF1D7A36"),
    ];

    public static bool IsLight { get; private set; }
    public static event Action? Changed;

    public static void Start(Application app)
    {
        Icons.Register(app.Resources);
        Paint(app);
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/LanDrop;component/Theme.xaml") });
        Settings.Changed += name => { if (name is nameof(Settings.Theme) or nameof(Settings.Accent) or nameof(Settings.Outline) or nameof(Settings.Backdrop)) Paint(app); };
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General) app.Dispatcher.BeginInvoke(() => Paint(app));
        };
    }

    public static void Refresh() => Paint(Application.Current);

    static void Paint(Application app)
    {
        IsLight = Settings.Current.Theme switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1
        };
        foreach (var (key, dark, light) in Colors) Put(key, IsLight ? light : dark);
        Put("Accent", Settings.Current.Accent);
        Put("PaneDim", !IsLight ? "#A0FFFFFF" : GlassPane.Active ? "#D41D1D1F" : "#A61D1D1F"); // o vidro claro pede texto mais forte
        Put("SliderFill", IsLight ? Settings.Current.Accent : "#FFFFFFFF");
        Changed?.Invoke();

        void Put(string key, string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            // Sem contorno, some; com Liquid Glass quase some, porque ele ja tem a propria borda.
            if (key == "PanelRim") brush.Opacity = !Settings.Current.Outline ? 0 : GlassPane.Liquid ? 0.35 : 1;
            brush.Freeze();
            app.Resources[key] = brush;
        }
    }

    /// <summary>O destaque, escurecido ate um texto branco por cima ficar legivel (contraste de 4,5).</summary>
    public static string Strong()
    {
        var c = (Color)ColorConverter.ConvertFromString(Settings.Current.Accent);
        double r = c.R, g = c.G, b = c.B;
        while (1.05 / (0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b) + 0.05) < 4.55) { r *= 0.97; g *= 0.97; b *= 0.97; }
        return $"#{(int)r:x2}{(int)g:x2}{(int)b:x2}";

        static double Lin(double v) => (v /= 255) <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }
}
