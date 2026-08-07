using NurAks.Common.Models;

namespace NurAks.Common.Interfaces;

/// <summary>
/// Interface for edge lighting service.
/// </summary>
public interface IEdgeLightingService : IDisposable
{
    Task InitializeAsync();
    void ApplyConfig(EdgeLightingConfig config);
    void Start();
    void Stop();
}
