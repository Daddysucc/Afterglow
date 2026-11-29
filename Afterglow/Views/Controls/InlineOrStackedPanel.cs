using System;
using Avalonia;
using Avalonia.Controls;

namespace Afterglow.Views.Controls;

/// <summary>
/// Lays out its first child with its second one at the end of the same line, when they fit side
/// by side in the width it's given (the first one taking up the rest of the line), or the second
/// one under the first one otherwise (e.g. a menu row with its options, which would otherwise make
/// the row too wide in some languages).
/// </summary>
public class InlineOrStackedPanel : Panel
{
    // Space between the two children, when they're side by side
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<
        InlineOrStackedPanel,
        double
    >(nameof(Spacing));

    // Space around the second child, when it's under the first one
    public static readonly StyledProperty<Thickness> StackedMarginProperty =
        AvaloniaProperty.Register<InlineOrStackedPanel, Thickness>(nameof(StackedMargin));

    private bool _isInline = true;

    static InlineOrStackedPanel() =>
        AffectsMeasure<InlineOrStackedPanel>(SpacingProperty, StackedMarginProperty);

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public Thickness StackedMargin
    {
        get => GetValue(StackedMarginProperty);
        set => SetValue(StackedMarginProperty, value);
    }

    private Control? Main => Children.Count > 0 ? Children[0] : null;

    // (only while it's visible)
    private Control? Trailing => Children.Count > 1 && Children[1].IsVisible ? Children[1] : null;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Main is not { } main)
            return default;

        if (Trailing is not { } trailing)
        {
            _isInline = true;
            main.Measure(availableSize);
            return main.DesiredSize;
        }

        // How wide each would like to be, with as much room as it wants
        main.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        trailing.Measure(new Size(double.PositiveInfinity, availableSize.Height));

        var inlineWidth = main.DesiredSize.Width + Spacing + trailing.DesiredSize.Width;
        _isInline = inlineWidth <= availableSize.Width;

        if (_isInline)
        {
            main.Measure(
                new Size(
                    Math.Max(0, availableSize.Width - Spacing - trailing.DesiredSize.Width),
                    availableSize.Height
                )
            );

            return new Size(
                inlineWidth,
                Math.Max(main.DesiredSize.Height, trailing.DesiredSize.Height)
            );
        }

        var margin = StackedMargin;
        main.Measure(availableSize);
        trailing.Measure(
            new Size(
                Math.Max(0, availableSize.Width - margin.Left - margin.Right),
                double.PositiveInfinity
            )
        );

        return new Size(
            Math.Max(
                main.DesiredSize.Width,
                trailing.DesiredSize.Width + margin.Left + margin.Right
            ),
            main.DesiredSize.Height + margin.Top + trailing.DesiredSize.Height + margin.Bottom
        );
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Main is not { } main)
            return finalSize;

        if (Children.Count > 1 && !Children[1].IsVisible)
            Children[1].Arrange(default);

        if (Trailing is not { } trailing)
        {
            main.Arrange(new Rect(finalSize));
            return finalSize;
        }

        if (_isInline)
        {
            var trailingWidth = trailing.DesiredSize.Width;
            var mainWidth = Math.Max(0, finalSize.Width - Spacing - trailingWidth);

            main.Arrange(new Rect(0, 0, mainWidth, finalSize.Height));
            trailing.Arrange(
                new Rect(
                    finalSize.Width - trailingWidth,
                    (finalSize.Height - trailing.DesiredSize.Height) / 2,
                    trailingWidth,
                    trailing.DesiredSize.Height
                )
            );
        }
        else
        {
            var margin = StackedMargin;
            var mainHeight = main.DesiredSize.Height;

            main.Arrange(new Rect(0, 0, finalSize.Width, mainHeight));
            trailing.Arrange(
                new Rect(
                    margin.Left,
                    mainHeight + margin.Top,
                    Math.Max(0, finalSize.Width - margin.Left - margin.Right),
                    trailing.DesiredSize.Height
                )
            );
        }

        return finalSize;
    }
}
