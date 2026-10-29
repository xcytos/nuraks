using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for Wallpaper Diagnostics Mode (spec §12).
/// Provides focused checks for the NurAks host and desktop-layer hypothesis.
/// </summary>
public partial class WallpaperDiagnosticsViewModel : ObservableRecipient, ISupportInitialize
{
    private readonly ObservableCollection<DiagnosticResult> _results = new();
    public ReadOnlyObservableCollection<DiagnosticResult> Results { get; }

    [ObservableProperty]
    private TopologySnapshot? _currentSnapshot;

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private string _progressMessage = "Ready";

    public WallpaperDiagnosticsViewModel()
    {
        Results = new ReadOnlyObservableCollection<DiagnosticResult>(_results);
    }

    public void Initialize(IServiceProvider services) { }

    public void UpdateSnapshot(TopologySnapshot? snapshot)
    {
        CurrentSnapshot = snapshot;
    }

    public void RunDiagnostics()
    {
        IsRunning = true;
        ProgressMessage = "Running diagnostics...";

        var rules = new Core.Diagnostics.DiagnosticRules(CurrentSnapshot!);
        var results = rules.RunAll();

        _results.Clear();
        foreach (var r in results)
            _results.Add(r);

        ProgressMessage = $"Completed: {_results.Count(r => r.Verdict.ToString().StartsWith("Pass"))} PASS, " +
                          $"{_results.Count(r => r.Verdict.ToString().StartsWith("Fail"))} FAIL, " +
                          $"{_results.Count(r => r.Verdict.ToString().StartsWith("Warn"))} WARN";
        IsRunning = false;
    }

    /// <summary>
    /// Guided checklist per spec §12.1 Visual verification.
    /// </summary>
    public bool VerifyVisualCheck(string? notes = null)
    {
        // This would trigger the visual verification workflow
        // In a full implementation, this opens a checklist UI
        return true;
    }
}

