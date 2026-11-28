using Avalonia;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>Equal-width cards fill each row, wrapping before a card would be narrower than its readable minimum.</summary>
internal sealed class BoardGalleryGrid : Panel
{
    private const double MinimumCardWidth = 150;

    private const double Gap = 10;

    private double _rowHeight;

    protected override Size MeasureOverride( Size availableSize )
    {
        var columns = Columns( availableSize.Width );
        var width = CardWidth( availableSize.Width, columns );
        _rowHeight = 0;
        foreach ( var child in Children )
        {
            child.Measure( new Size( width, double.PositiveInfinity ) );
            _rowHeight = Math.Max( _rowHeight, child.DesiredSize.Height );
        }

        var rows = (Children.Count + columns - 1) / columns;

        return new Size( availableSize.Width, Math.Max( 0, rows * (_rowHeight + Gap) - Gap ) );
    }

    protected override Size ArrangeOverride( Size finalSize )
    {
        var columns = Columns( finalSize.Width );
        var width = CardWidth( finalSize.Width, columns );
        for ( var index = 0; index < Children.Count; index++ )
        {
            Children[index].Arrange( new Rect( index % columns * (width + Gap), index / columns * (_rowHeight + Gap), width, _rowHeight ) );
        }

        return finalSize;
    }

    private static int Columns( double width ) => Math.Max( 1, ( int ) Math.Floor( (width + Gap) / (MinimumCardWidth + Gap) ) );

    private static double CardWidth( double width, int columns ) => Math.Max( 0, (width - (columns - 1) * Gap) / columns );
}
