using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchLongPressRoutingTests
{
    [Theory]
    [InlineData( "toolbar" )]
    [InlineData( "palette" )]
    [InlineData( "menu" )]
    [InlineData( "picker" )]
    [InlineData( "properties" )]
    [InlineData( "help" )]
    public void HoldingChromeKeepsItsOrdinaryPressPolicy( string surface )
    {
        var s = PanelScenario.Selected( );
        s.App.ApplyConfiguration( s.App.State.Config with { Touch = new( ) { Gestures = true } } );
        if ( surface == "picker" )
        {
            s.App.OpenColorPicker( );
        }
        else if ( surface != "toolbar" )
        {
            PanelScenario.Open( s, surface );
        }

        s.App.SettleVisualTransitions( );
        var point = s.App
            .Build( )
            .First( node => node.Key.Owner.StartsWith( surface + ":", StringComparison.Ordinal ) ).Bounds.Center;
        Assert.Equal( TouchPressPolicy.Ordinary, s.App.ClassifyTouchPress( point, Modifiers.None ) );
        Change( s, point, TouchPhase.Down );
        s.Advance( 600 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is LongPressVisual );
        Change( s, point, TouchPhase.Up );
        if ( surface != "menu" )
        {
            Assert.DoesNotContain( "menu", s.Surfaces );
        }
    }

    [Fact]
    public void HoldingAPanArrowRepeatsWithoutBecomingACanvasHold( )
    {
        var config = new AppConfig { Touch = new( ) { Gestures = true }, Ui = new( ) { ReducedMotion = ReducedMotion.On } };
        var s = Scenario.StartCanvas( config );
        s.Command( CommandNames.ToggleWhiteboard );
        var point = s.App
            .Build( )
            .Single( node => node.Key.Owner == "zoom-pill:move-right" ).Bounds.Center;
        Assert.Equal( TouchPressPolicy.Ordinary, s.App.ClassifyTouchPress( point, Modifiers.None ) );
        Change( s, point, TouchPhase.Down );
        Assert.Equal( 200, s.App.State.Viewport.Offset.X );
        s.Advance( 400 );
        s.Advance( 100 );
        Assert.Equal( 600, s.App.State.Viewport.Offset.X );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is LongPressVisual );
        Change( s, point, TouchPhase.Up );
        s.Advance( 500 );

        Assert.Equal( 600, s.App.State.Viewport.Offset.X );
        Assert.DoesNotContain( "menu", s.Surfaces );
    }

    [Fact]
    public void AHoldDuringTextEditingHasNoNewBehavior( )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "Keep editing" );
        Assert.Contains( "text", touch.Scenario.Surfaces );
        touch.Down( 1, 250, 210 );
        touch.Scenario.Advance( 600 );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        touch.Up( 1, 250, 210 );

        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
        Assert.Contains( "text", touch.Scenario.Surfaces );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MouseAndPenStillStartTextOnPress( bool pen )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario.Command( CommandNames.EnterTextMode );
        var press = new PointerButton( touch.App.State.Clock.Timestamp, new( 300, 300 ), MouseButton.Left, true, Modifiers.None );
        touch.Scenario.Send( press with { Pressure = pen ? 0.5f : null } );
        Assert.Contains( "text", touch.Scenario.Surfaces );
        touch.Scenario.Advance( 600 );
        touch.Scenario.Send( press with { Pressed = false } );

        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
    }

    [Fact]
    public void GesturesOffKeepImmediateCalloutPlacementEvenForAHold( )
    {
        var touch = new TouchViewDriver( options: new( false ) );
        touch.Scenario.Command( CommandNames.EnterCalloutMode );
        touch.Down( 1, 300 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        touch.Scenario.Advance( 600 );
        touch.Up( 1, 300 );

        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
    }

    [Fact]
    public void AReducedMotionReloadAppliesToTheNextHoldWithoutChangingTouchSettings( )
    {
        var config = new AppConfig { Touch = new( ) { Gestures = true }, Ui = new( ) { ReducedMotion = ReducedMotion.Off } };
        var s = Scenario.StartCanvas( config );
        s.Command( CommandNames.EnterSelectMode );
        var point = new Point2( 300, 300 );
        Change( s, point, TouchPhase.Down );
        s.Advance( 200 );
        Assert.Contains( s.App.Build( ), node => node.Payload is LongPressVisual );
        s.Send( new TouchCanceled( s.App.State.Clock.Timestamp, 1, TouchCancelReason.Compositor, true ) );
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        Change( s, point, TouchPhase.Down, sequence: 2 );
        s.Advance( 350 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is LongPressVisual );
        s.Advance( 150 );
        Assert.Contains( s.App.Build( ), node => node.Payload is LongPressVisual { Progress: 1 } );
        Change( s, point, TouchPhase.Up, sequence: 2 );
        Assert.Contains( "menu", s.Surfaces );
    }

    private static void Change( Scenario s, Point2 point, TouchPhase phase, long sequence = 1 )
    {
        var now = s.App.State.Clock.Timestamp;
        s.Send( new TouchFrame( now, sequence, 0, [new( 1, 42, point, phase, now, 0 )], Modifiers.None, true ) );
    }
}
