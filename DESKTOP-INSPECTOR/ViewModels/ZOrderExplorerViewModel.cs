using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for the Z-Order Explorer (spec §11).
/// Shows ordered top-level windows and sibling order.
/// </summary>
public partial class ZOrderExplorerViewModel : ObservableRecipient, ISupportInitialize
{
    private readonly ObservableCollection<WindowRecord> _topLevelWindows = new();
    public ReadOnlyObservableCollection<WindowRecord> TopLevelWindows { get; }

    [ObservableProperty]
    private string _scope = "Top-Level Z-Order";

    [ObservableProperty]
    private WindowRecord? _selectedWindow;

    public ZOrderExplorerViewModel()
    {
        TopLevelWindows = new ReadOnlyObservableCollection<WindowRecord>(_topLevelWindows);
    }

    public void Initialize(IServiceProvider services) { }

    public void UpdateSnapshot(TopologySnapshot? snapshot)
    {
        _topLevelWindows.Clear();
        if (snapshot == null) return;

        foreach (var w in snapshot.Windows
            .Where(w => w.IsTopLevel)
            .OrderBy(w => w.ZOrderIndex))
        {
            _topLevelWindows.Add(w);
        }
    }

    public void CompareTwo(IntPtr hwndA, IntPtr hwndB)
    {
        var a = _topLevelWindows.FirstOrDefault(w => w.HWND == hwndA);
        var b = _topLevelWindows.FirstOrDefault(w => w.HWND == hwndB);
        if (a != null && b != null)
        {
            var relationship = a.OwnerHWND == b.HWND ? "Owner/Owned" :
                              a.ParentHWND == b.HWND ? "Parent/Child" :
                              "Same top-level scope";
        }
    }
}

