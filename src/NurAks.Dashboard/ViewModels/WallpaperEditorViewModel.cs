using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Wallpaper;
using System.Collections.ObjectModel;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// View model for the wallpaper editor page with live preview and uniform sliders.
/// Evidence: rules.md:103-104 — ObservableProperty + RelayCommand conventions
/// Evidence: MainViewModel.cs:52 — PatternPreset stored keyed by pattern ID
/// Evidence: GA017-CP002 "smoke-test trick: navigate in MainWindow ctor for headless XAML verification"
/// </summary>
public partial class WallpaperEditorViewModel : ViewModelBase
{
    private readonly IWallpaperEngine _engine;
    private readonly WallpaperConfig _config;
    private IWallpaperPattern? _activePattern;

    [ObservableProperty]
    private string _patternName = "";

    [ObservableProperty]
    private string _patternDescription = "";

    [ObservableProperty]
    private string _patternCategory = "";

    [ObservableProperty]
    private bool _supportsRgbSync;

    [ObservableProperty]
    private bool _isLivePreview;

    [ObservableProperty]
    private int _previewWidth = 1920;

    [ObservableProperty]
    private int _previewHeight = 1080;

    public ObservableCollection<WallpaperUniformParam> UniformParams { get; } = new();

    public WallpaperConfig Config => _config;

    public WallpaperEditorViewModel()
    {
        _engine = new WallpaperEngine();
        _config = new WallpaperConfig();
    }

    public WallpaperEditorViewModel(IWallpaperEngine engine, string patternId)
    {
        _engine = engine;
        _config = new WallpaperConfig();
        Initialize(patternId);
    }

    public void Initialize(string patternId)
    {
        _activePattern = new WallpaperPatternRegistry().Get(patternId);
        if (_activePattern == null) return;

        PatternName = _activePattern.Name;
        PatternDescription = _activePattern.Description;
        PatternCategory = _activePattern.Category.ToString();
        SupportsRgbSync = _activePattern.SupportsRgbSync;

        // Populate uniform params
        UniformParams.Clear();
        var uniformSet = _activePattern is IWallpaperPattern wp
            ? wp.GetUniformParams()
            : new WallpaperUniformSet();

        foreach (var param in uniformSet.Params)
        {
            _config.PatternParams[param.Key] = param.DefaultValue;
            UniformParams.Add(param);
        }

        IsLivePreview = true;
        _engine.ApplyConfig(_config);
    }

    public float GetUniformValue(string key)
    {
        return _config.PatternParams.TryGetValue(key, out var val) ? val : 0.5f;
    }

    public void SetUniformValue(string key, float value)
    {
        _config.PatternParams[key] = value;
        _engine.ApplyConfig(_config); // Live update
    }

    [RelayCommand]
    private void ApplyChanges()
    {
        if (_activePattern == null) return;

        _config.PatternId = UniformParams.Count > 0 ? _config.PatternId : string.Empty;
        _engine.ApplyConfig(_config);
    }

    [RelayCommand]
    private void SavePreset(string presetName)
    {
        // Store preset in config
        _config.PatternId = _config.PatternId;
        var preset = new Dictionary<string, float>(_config.PatternParams);
        // In a full implementation, this would save to PresetManager
        OnPropertyChanged(nameof(Config));
    }

    [RelayCommand]
    private void ResetUniforms()
    {
        UniformParams.Clear();
        _config.PatternParams.Clear();
        Initialize(_config.PatternId);
    }
}
