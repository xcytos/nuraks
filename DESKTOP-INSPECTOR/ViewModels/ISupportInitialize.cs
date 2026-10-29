using NurAks.DesktopInspector.Core.Models;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// Interface for view models that need initialization with the service provider.
/// </summary>
public interface ISupportInitialize
{
    void Initialize(IServiceProvider services);
}
