namespace NurAks.Common.Interfaces;

/// <summary>
/// Base interface for all visual layers in NurAks.
/// Each layer renders independently on the overlay.
/// </summary>
public interface ILayer
{
    /// <summary>Unique identifier for this layer.</summary>
    string Id { get; }

    /// <summary>Display name for UI.</summary>
    string Name { get; }

    /// <summary>Whether this layer is currently enabled.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Layer opacity (0.0 to 1.0).</summary>
    float Opacity { get; set; }

    /// <summary>Render order (lower renders first).</summary>
    int ZIndex { get; set; }

    /// <summary>Initialize the layer with rendering context.</summary>
    Task InitializeAsync();

    /// <summary>Render the layer for the current frame.</summary>
    /// <param name="timestamp">Frame timestamp for animations.</param>
    Task RenderAsync(double timestamp);

    /// <summary>Cleanup resources.</summary>
    Task DisposeAsync();
}
