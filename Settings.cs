using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace LanDrop;

public enum ThemeChoice { Auto, Light, Dark }
/// <summary>O fundo do cartao e do QR code: cor lisa, vidro com desfoque ou Liquid Glass.</summary>
public enum Backdrop { Solid, Blur, Liquid }
public enum ScreenCorner { TopLeft, TopRight, BottomLeft, BottomRight }

/// <summary>Ajustes da pessoa, em %USERPROFILE%\.landrop\settings.json. Cada mudanca vale na hora.</summary>
public sealed class Settings : INotifyPropertyChanged
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    static string _file = "";

    public static Settings Current { get; private set; } = new();
    public static event Action<string>? Changed;

    ThemeChoice _theme;
    ScreenCorner _corner = ScreenCorner.BottomRight;
    string _accent = "#0A84FF", _folder = "";
    int _seconds = 10;
    double _scale = 1, _rounding = 18, _opacity = 1;
    bool _copyText = true, _sound = true, _autoUpdate = true, _discoverable = true, _outline = true;
    Backdrop _backdrop;
    double _glassTint = 0.2, _frost = 24, _glassBlur = 6, _glassDepth = 90, _glassBezel = 16, _glassDispersion = 0.02;
    DispatcherTimer? _save;
    bool _loaded;

    public ThemeChoice Theme { get => _theme; set => Set(ref _theme, value); }
    public string Accent { get => _accent; set { if (Regex.IsMatch(value ?? "", "^#[0-9A-Fa-f]{6}$")) Set(ref _accent, value!); } }
    /// <summary>Vazio: Downloads\LanDrop.</summary>
    public string Folder { get => _folder; set => Set(ref _folder, value ?? ""); }
    public bool CopyText { get => _copyText; set => Set(ref _copyText, value); }
    /// <summary>Nome novo no arquivo: ate a 0.3.0 vinha desligado, e o valor antigo nao foi escolha de ninguem.</summary>
    [JsonPropertyName("Chime")] public bool Sound { get => _sound; set => Set(ref _sound, value); }
    public bool AutoUpdate { get => _autoUpdate; set => Set(ref _autoUpdate, value); }
    /// <summary>Aparece quando um celular procura PCs.</summary>
    public bool Discoverable { get => _discoverable; set => Set(ref _discoverable, value); }
    public ScreenCorner Corner { get => _corner; set => Set(ref _corner, value); }
    /// <summary>Zero: fica ate a pessoa fechar.</summary>
    public int Seconds { get => _seconds; set => Set(ref _seconds, Math.Clamp(value, 0, 120)); }
    public double Scale { get => _scale; set => Set(ref _scale, Math.Clamp(value, 0.8, 1.5)); }
    public double Rounding { get => _rounding; set => Set(ref _rounding, Math.Clamp(value, 4, 30)); }
    public double Opacity { get => _opacity; set => Set(ref _opacity, Math.Clamp(value, 0.6, 1)); }

    public bool Outline { get => _outline; set => Set(ref _outline, value); }
    public Backdrop Backdrop { get => _backdrop; set => Set(ref _backdrop, value); }
    public double GlassTint { get => _glassTint; set => Set(ref _glassTint, Math.Clamp(value, 0, 0.9)); }
    /// <summary>Desfoque do Vidro; o do Liquid Glass e outro, bem menor.</summary>
    public double Frost { get => _frost; set => Set(ref _frost, Math.Clamp(value, 4, 60)); }
    public double GlassBlur { get => _glassBlur; set => Set(ref _glassBlur, Math.Clamp(value, 0, 30)); }
    /// <summary>Quanto o vidro puxa o que esta em volta.</summary>
    public double GlassDepth { get => _glassDepth; set => Set(ref _glassDepth, Math.Clamp(value, 0, 160)); }
    public double GlassBezel { get => _glassBezel; set => Set(ref _glassBezel, Math.Clamp(value, 4, 40)); }
    public double GlassDispersion { get => _glassDispersion; set => Set(ref _glassDispersion, Math.Clamp(value, 0, 0.1)); }

    [JsonIgnore] public double PaneBlur => Backdrop == Backdrop.Liquid ? GlassBlur : Frost;

    public void ResetGlass()
    {
        var n = new Settings();
        (GlassTint, Frost, GlassBlur, GlassDepth, GlassBezel, GlassDispersion) = (n.GlassTint, n.Frost, n.GlassBlur, n.GlassDepth, n.GlassBezel, n.GlassDispersion);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        if (!_loaded) return;
        PropertyChanged?.Invoke(this, new(name));
        Changed?.Invoke(name);
        // Espera o controle deslizante parar antes de gravar.
        if (_save is null)
        {
            _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _save.Tick += (_, _) => Flush();
        }
        _save.Stop();
        _save.Start();
    }

    /// <summary>Grava o que estiver pendente.</summary>
    public void Flush()
    {
        if (_save is not { IsEnabled: true }) return;
        _save.Stop();
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(this, Options));
        File.Move(_file + ".tmp", _file, true);
    }

    public static void Load(string folder)
    {
        Directory.CreateDirectory(folder);
        _file = Path.Combine(folder, "settings.json");
        try { if (File.Exists(_file)) Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(_file), Options) ?? new(); }
        catch (JsonException) { File.Copy(_file, _file + ".invalido", true); }
        Current._loaded = true;
    }
}
