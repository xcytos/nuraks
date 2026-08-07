using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NurAks.Common;

/// <summary>
/// Base class for all ViewModels in NurAks.
/// Provides INotifyPropertyChanged and ICommand support.
/// </summary>
public abstract partial class ViewModelBase : ObservableObject
{
    /// <summary>Whether data is currently loading.</summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>Status message for UI feedback.</summary>
    [ObservableProperty]
    private string _statusMessage = string.Empty;

    /// <summary>Whether the view model is initialized.</summary>
    public bool IsInitialized { get; protected set; }

    /// <summary>Initialize the view model.</summary>
    public virtual async Task InitializeAsync()
    {
        if (IsInitialized) return;

        IsLoading = true;
        StatusMessage = "Initializing...";

        try
        {
            await OnInitializeAsync();
            IsInitialized = true;
            StatusMessage = "Ready";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
            throw;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Override for custom initialization logic.</summary>
    protected virtual Task OnInitializeAsync() => Task.CompletedTask;

    /// <summary>Refresh the view model state.</summary>
    [RelayCommand]
    public virtual async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            await OnRefreshAsync();
            StatusMessage = "Refreshed";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Override for custom refresh logic.</summary>
    protected virtual Task OnRefreshAsync() => Task.CompletedTask;
}
