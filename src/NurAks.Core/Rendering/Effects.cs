using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;

namespace NurAks.Core.Rendering;

/// <summary>
/// Helper methods for rendering effects.
/// </summary>
public static class Effects
{
    /// <summary>Apply Gaussian blur to a source.</summary>
    public static ICanvasImage Blur(ICanvasImage source, float blurAmount)
    {
        return new GaussianBlurEffect
        {
            Source = source,
            BlurAmount = blurAmount,
            Optimization = EffectOptimization.Speed
        };
    }

    /// <summary>Apply opacity to a source.</summary>
    public static ICanvasImage Opacity(ICanvasImage source, float opacity)
    {
        return new OpacityEffect
        {
            Source = source,
            Opacity = opacity
        };
    }

    /// <summary>Apply color matrix to a source.</summary>
    public static ICanvasImage ColorMatrix(ICanvasImage source, float r, float g, float b, float a)
    {
        return new ColorMatrixEffect
        {
            Source = source,
            ColorMatrix = new Matrix5x4
            {
                M11 = r, M12 = 0, M13 = 0, M14 = 0,
                M21 = 0, M22 = g, M23 = 0, M24 = 0,
                M31 = 0, M32 = 0, M33 = b, M34 = 0,
                M41 = 0, M42 = 0, M43 = 0, M44 = a,
                M51 = 0, M52 = 0, M53 = 0, M54 = 0
            }
        };
    }

    /// <summary>Create a glow effect by blurring and blending.</summary>
    public static ICanvasImage Glow(ICanvasImage source, float blurAmount, float intensity)
    {
        var blurred = Blur(source, blurAmount);
        return Opacity(blurred, intensity);
    }
}
