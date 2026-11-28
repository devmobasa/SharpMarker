using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace Tessera;

/// <summary>
/// Places its end element beside its start element, or below it when the start would be left narrower than
/// <see cref="MinStartWidth"/>. An end element no wider than <see cref="CompactWidth"/>, such as a switch, stays beside the start
/// at every width. Beside, both are centred vertically; below, the end keeps its own width at <see cref="StackedAlignment"/>.
/// </summary>
public sealed class AdaptiveRow : Panel
{
    public AdaptiveRow( Control start, Control end )
    {
        ArgumentNullException.ThrowIfNull( start );
        ArgumentNullException.ThrowIfNull( end );

        Children.Add( start );
        Children.Add( end );
    }

    /// <summary>The space between the start and the end beside it.</summary>
    public double Gap { get; init; } = 16;

    /// <summary>The space between the start and the end below it.</summary>
    public double StackGap { get; init; } = 8;

    /// <summary>The end column's width beside the start; when unset, the end's own width.</summary>
    public double EndWidth { get; init; } = double.NaN;

    public double MinStartWidth { get; init; } = 200;

    public double CompactWidth { get; init; } = 64;

    public HorizontalAlignment StackedAlignment { get; init; } = HorizontalAlignment.Left;

    /// <summary>True when the last layout placed the end element below the start.</summary>
    public bool IsStacked { get; private set; }

    /// <summary>Beside each other, align both to the top instead of centring them.</summary>
    public bool IsTopAligned { get; init; }

    private Control Start => Children[0];

    private Control End => Children[1];

    protected override Size MeasureOverride( Size availableSize )
    {
        End.Measure( new Size( availableSize.Width, double.PositiveInfinity ) );
        var column = Column( availableSize.Width );
        if ( column is { } beside )
        {
            var startWidth = double.IsInfinity( availableSize.Width ) ? double.PositiveInfinity : Math.Max( 0, availableSize.Width - Gap - beside );
            Start.Measure( new Size( startWidth, double.PositiveInfinity ) );
            var width = double.IsInfinity( availableSize.Width ) ? Start.DesiredSize.Width + Gap + beside : availableSize.Width;

            return new Size( width, Math.Max( Start.DesiredSize.Height, End.DesiredSize.Height ) );
        }

        Start.Measure( new Size( availableSize.Width, double.PositiveInfinity ) );

        return new Size( availableSize.Width, Start.DesiredSize.Height + StackGap + End.DesiredSize.Height );
    }

    protected override Size ArrangeOverride( Size finalSize )
    {
        var column = Column( finalSize.Width );
        IsStacked = column is null;
        if ( column is { } beside )
        {
            var startHeight = Start.DesiredSize.Height;
            var endHeight = End.DesiredSize.Height;
            var startY = IsTopAligned ? 0 : (finalSize.Height - startHeight) / 2;
            var endY = IsTopAligned ? 0 : (finalSize.Height - endHeight) / 2;
            Start.Arrange( new Rect( 0, startY, Math.Max( 0, finalSize.Width - Gap - beside ), startHeight ) );
            End.Arrange( new Rect( finalSize.Width - beside, endY, beside, endHeight ) );

            return finalSize;
        }

        var start = Start.DesiredSize;
        var end = End.DesiredSize;
        var x = StackedAlignment == HorizontalAlignment.Right ? Math.Max( 0, finalSize.Width - end.Width ) : 0;
        Start.Arrange( new Rect( 0, 0, finalSize.Width, start.Height ) );
        End.Arrange( new Rect( x, start.Height + StackGap, Math.Min( finalSize.Width, end.Width ), end.Height ) );

        return finalSize;
    }

    /// <summary>The end column's width when the end fits beside the start at <paramref name="width"/>, otherwise null.</summary>
    private double? Column( double width )
    {
        var own = End.DesiredSize.Width;
        var column = double.IsNaN( EndWidth ) ? own : EndWidth;
        if ( double.IsInfinity( width ) || width - Gap - column >= MinStartWidth )
        {
            return column;
        }

        return own <= CompactWidth ? own : null;
    }
}
