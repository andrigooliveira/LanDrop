using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace LanDrop;

public enum ThemeChoice { Auto, Light, Dark }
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
    bool _copyText = true, _sound, _autoUpdate = true;
    DispatcherTimer? _save;
    bool _loaded;

    public ThemeChoice Theme { get => _theme; set => Set(ref _theme, value); }
    public string Accent { get => _accent; set { if (Regex.IsMatch(value ?? "", "^#[0-9A-Fa-f]{6}$")) Set(ref _accent, value!); } }
    /// <summary>Vazio: Downloads\LanDrop.</summary>
    public string Folder { get => _folder; set => Set(ref _folder, value ?? ""); }
    public bool CopyText { get => _copyText; set => Set(ref _copyText, value); }
    public bool Sound { get => _sound; set => Set(ref _sound, value); }
    public bool AutoUpdate { get => _autoUpdate; set => Set(ref _autoUpdate, value); }
    public ScreenCorner Corner { get => _corner; set => Set(ref _corner, value); }
    /// <summary>Zero: fica ate a pessoa fechar.</summary>
    public int Seconds { get => _seconds; set => Set(ref _seconds, Math.Clamp(value, 0, 120)); }
    public double Scale { get => _scale; set => Set(ref _scale, Math.Clamp(value, 0.8, 1.5)); }
    public double Rounding { get => _rounding; set => Set(ref _rounding, Math.Clamp(value, 4, 30)); }
    public double Opacity { get => _opacity; set => Set(ref _opacity, Math.Clamp(value, 0.6, 1)); }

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
