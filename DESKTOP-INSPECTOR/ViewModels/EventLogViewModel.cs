using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for the Event Log (spec §13).
/// Shows timestamped events with severity, category, target, and details.
/// </summary>
public partial class EventLogViewModel : ObservableRecipient, ISupportInitialize
{
    private readonly ObservableCollection<TopologyEvent> _events = new();
    public ReadOnlyObservableCollection<TopologyEvent> Events { get; }

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    private bool _followEnabled = true;

    [ObservableProperty]
    private EventSeverity _minSeverity = EventSeverity.Info;

    [ObservableProperty]
    private EventCategory? _selectedCategory;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public EventLogViewModel()
    {
        Events = new ReadOnlyObservableCollection<TopologyEvent>(_events);
    }

    public void Initialize(IServiceProvider services) { }

    public void AddEvent(TopologyEvent evt)
    {
        if (IsPaused) return;
        if ((int)evt.Severity < (int)MinSeverity) return;
        if (SelectedCategory.HasValue && evt.Category != SelectedCategory.Value) return;

        _events.Add(evt);
        TrimEvents();
    }

    private void TrimEvents()
    {
        // Keep last 1000 events
        while (_events.Count > 1000)
            _events.RemoveAt(0);
    }

    public void ClearView()
    {
        _events.Clear();
    }
}

