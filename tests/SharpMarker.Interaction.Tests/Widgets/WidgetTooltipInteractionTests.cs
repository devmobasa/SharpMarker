using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class WidgetTooltipInteractionTests
{

    [Fact]
    public void TooltipHasAGapAndAvoidsItsAnchor( )
    {
        var anchor = new Rect2( 40, 40, 90, 80 );
        var bounds = Popover.Anchor( anchor, new( 200, 28 ), new( 800, 600 ) );
        Assert.True( bounds.Top >= anchor.Bottom + 8 || bounds.Bottom <= anchor.Top - 8 );
    }

    [Fact]
    public void MouseHoverDoesNotFocusAndClickSuppressesTooltipUntilLeavingItsControl( )
    {
        var s = Scenario.Start( );
        var undo = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:edit.undo" ).Bounds.Center;

        s
            .Move( undo.X, undo.Y )
            .Advance( 250 );

        var visual = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:edit.undo" )
            .Payload );

        Assert.True( visual.Hovered );
        Assert.False( visual.Focused );
        s
            .Press( undo.X, undo.Y )
            .Release( )
            .Move( undo.X + 1, undo.Y )
            .Advance( 1000 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } );
        s.Command( CommandNames.FocusToolbar );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } );
    }
}
