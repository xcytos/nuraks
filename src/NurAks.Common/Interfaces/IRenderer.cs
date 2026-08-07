namespace NurAks.Common.Interfaces;

/// <summary>
/// GPU-accelerated rendering engine interface.
/// Handles Direct2D/Win2D initialization and drawing operations.
/// </summary>
public interface IRenderer : IDisposable
{
    /// <summary>Whether the renderer is initialized.</summary>
    bool IsInitialized { get; }

    /// <summary>Current frames per second.</summary>
    double CurrentFps { get; }

    /// <summary>Initialize the rendering engine.</summary>
    Task InitializeAsync(IntPtr windowHandle);

    /// <summary>Begin a new frame.</summary>
    void BeginFrame();

    /// <summary>End the current frame and present.</summary>
    void EndFrame();

    /// <summary>Clear the render target.</summary>
    void Clear();

    /// <summary>Draw a filled rectangle.</summary>
    void DrawRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a);

    /// <summary>Draw a rectangle with blur effect.</summary>
    void DrawBlurredRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a, float blurRadius);

    /// <summary>Draw a gradient rectangle.</summary>
    void DrawGradientRectangle(float x, float y, float width, float height, 
        byte r1, byte g1, byte b1, byte a1, 
        byte r2, byte g2, byte b2, byte a2,
        bool horizontal);

    /// <summary>Set opacity for subsequent draw operations.</summary>
    void SetOpacity(float opacity);

    /// <summary>Reset opacity to 1.0.</summary>
    void ResetOpacity();
}
