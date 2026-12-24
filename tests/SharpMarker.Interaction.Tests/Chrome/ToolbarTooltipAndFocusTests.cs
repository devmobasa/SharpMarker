using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolbarTooltipAndFocusTests
{

    [Fact]
    public void PointerLeaveClearsToolbarTooltip( )
    {
        var s = Scenario.Start( );
        var undo = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:edit.undo" );

        s
            .Move( undo.Bounds.Center.X, undo.Bounds.Center.Y )
            .Advance( 250 );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } );
        s
            .Move( 700, 500 )
            .Advance( 1000 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Tooltip } );
    }

    [Fact]
    public void HiddenToolbarRetiresFocusAndDoesNotResumeAnOlderHeldKey( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.Right );

        var origin = Assert.Single( s.Scene.Shapes ).Placement.Origin;

        s
            .Key( TestKeys.ShiftF8 )
            .Key( "Shift+F9" );

        Assert.Equal( "canvas", s.App.Router.ResolveKeyOwner( new KeyEvent( 0, KeyCode.Delete, "", true, false, Modifiers.None ) )
            .Surface!.Value.Value );

        s.Key( TestKeys.Right, repeat: true );
        Assert.Equal( origin, Assert.Single( s.Scene.Shapes )
            .Placement.Origin );

        s
            .Key( TestKeys.Right, pressed: false )
            .Key( TestKeys.Right );

        Assert.Equal( origin.X + 1, Assert.Single( s.Scene.Shapes )
            .Placement.Origin.X );
    }
}
