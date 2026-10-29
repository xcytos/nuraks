using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace NurAks.Dashboard;

/// <summary>
/// Simple WrapPanel for responsive grid layout of pattern cards.
/// Children wrap to the next row when they exceed the available width.
/// Supports horizontal orientation flow (left-to-right, top-to-bottom).
/// </summary>
public class WrapPanel : Panel
{
    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register("Spacing", typeof(double), typeof(WrapPanel), new PropertyMetadata(0.0));

    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Handle infinite width (e.g. inside ScrollViewer with no constraint)
        if (double.IsInfinity(availableSize.Width))
            availableSize = new Size(100000, availableSize.Height);

        // Guard against negative dimensions
        double effectiveWidth = Math.Max(0, availableSize.Width);
        double effectiveHeight = double.IsInfinity(availableSize.Height) ? 100000 : Math.Max(0, availableSize.Height);

        double width = 0;
        double height = 0;
        double rowWidth = 0;
        double rowHeight = 0;

        foreach (UIElement child in Children)
        {
            // Calculate remaining width — MUST be non-negative (Size constructor throws on negative)
            double remainingWidth = Math.Max(0, effectiveWidth - rowWidth);

            // If no space left in current row but we have content, wrap to next row
            if (remainingWidth == 0 && rowWidth > 0)
            {
                width = Math.Max(width, rowWidth);
                height += rowHeight + Spacing;
                rowWidth = 0;
                rowHeight = 0;
                remainingWidth = effectiveWidth;
            }

            var childConstraint = new Size(remainingWidth, double.PositiveInfinity);
            child.Measure(childConstraint);

            Size desired = child.DesiredSize;

            // Skip children with invalid sizes (NaN or negative)
            if (double.IsNaN(desired.Width) || desired.Width < 0 ||
                double.IsNaN(desired.Height) || desired.Height < 0)
                continue;

            // Handle child wider than available space — place it alone on its row
            if (desired.Width > effectiveWidth && rowWidth == 0)
            {
                width = Math.Max(width, effectiveWidth);
                height += desired.Height + Spacing;
                rowWidth = 0;
                rowHeight = 0;
                continue;
            }

            // Wrap if this child doesn't fit in the current row
            if (rowWidth > 0 && rowWidth + desired.Width > effectiveWidth)
            {
                width = Math.Max(width, rowWidth);
                height += rowHeight + Spacing;
                rowWidth = 0;
                rowHeight = 0;
            }

            rowWidth += desired.Width + Spacing;
            rowHeight = Math.Max(rowHeight, desired.Height);
        }

        if (Children.Count > 0)
        {
            width = Math.Max(width, rowWidth);
            height += rowHeight;
        }

        return new Size(Math.Max(0, width), Math.Max(0, height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double effectiveWidth = Math.Max(0, finalSize.Width);
        double effectiveHeight = double.IsInfinity(finalSize.Height) ? 100000 : Math.Max(0, finalSize.Height);

        double x = 0;
        double y = 0;
        double rowHeight = 0;

        foreach (UIElement child in Children)
        {
            Size desired = child.DesiredSize;

            // Skip children with invalid sizes
            if (double.IsNaN(desired.Width) || desired.Width < 0 ||
                double.IsNaN(desired.Height) || desired.Height < 0)
                continue;

            // Handle child wider than available space — stretch to available width
            if (desired.Width > effectiveWidth && x == 0)
            {
                child.Arrange(new Rect(0, y, effectiveWidth, Math.Max(0, desired.Height)));
                y += desired.Height + Spacing;
                continue;
            }

            // Wrap if child doesn't fit in current row
            if (x > 0 && x + desired.Width > effectiveWidth)
            {
                x = 0;
                y += rowHeight + Spacing;
                rowHeight = 0;
            }

            double arrangeX = Math.Max(0, x);
            double arrangeY = Math.Max(0, y);
            double arrangeW = Math.Min(desired.Width, Math.Max(0, effectiveWidth - arrangeX));
            double arrangeH = Math.Max(0, desired.Height);

            if (arrangeW > 0 && arrangeH > 0)
            {
                child.Arrange(new Rect(arrangeX, arrangeY, arrangeW, arrangeH));
            }

            x += desired.Width + Spacing;
            rowHeight = Math.Max(rowHeight, desired.Height);
        }

        return new Size(effectiveWidth, Math.Max(0, y + rowHeight));
    }
}
