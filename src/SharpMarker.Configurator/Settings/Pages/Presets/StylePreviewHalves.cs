using Avalonia;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>Shares the actual content width between boards, stacking them on a narrow page.</summary>
internal sealed class StylePreviewHalves : Panel
{
    private const double SideBySideMinimumWidth = 560;

    internal StylePreviewHalves( Control light, Control dark )
    {
        Children.Add( light );
        Children.Add( dark );
    }

    protected override Size MeasureOverride( Size availableSize )
    {
        var visible = VisibleHalves( );
        var beside = IsSideBySide( visible.Length, availableSize.Width );
        var width = beside ? (availableSize.Width - CompanionTheme.Unit) / 2 : availableSize.Width;
        var height = 0d;
        foreach ( var child in visible )
        {
            child.Measure( new Size( width, double.PositiveInfinity ) );
            height = beside ? Math.Max( height, child.DesiredSize.Height ) : height + child.DesiredSize.Height;
        }

        if ( !beside && visible.Length > 1 )
        {
            height += CompanionTheme.Unit;
        }

        return new Size( availableSize.Width, height );
    }

    protected override Size ArrangeOverride( Size finalSize )
    {
        var visible = VisibleHalves( );
        var beside = IsSideBySide( visible.Length, finalSize.Width );
        var width = beside ? (finalSize.Width - CompanionTheme.Unit) / 2 : finalSize.Width;
        var offset = 0d;
        foreach ( var child in visible )
        {
            var height = child.DesiredSize.Height;
            var area = beside ? new Rect( offset, 0, width, height ) : new Rect( 0, offset, width, height );
            child.Arrange( area );
            offset += (beside ? width : height) + CompanionTheme.Unit;
        }

        return finalSize;
    }

    private static bool IsSideBySide( int count, double width ) => count > 1 && width >= SideBySideMinimumWidth;

    private Control[] VisibleHalves( ) => Children
        .Where( child => child.IsVisible )
        .ToArray( );
}
