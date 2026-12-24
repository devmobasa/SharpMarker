using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchHelpTests
{
    private const long TouchSurfaceIdentity = 42;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MouseOnlyHidesTouchAndAFingerMakesItRelevantForTheRun( bool quick )
    {
        var s = Scenario.Start( size: new( 1280, 1000 ) );
        var command = quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp;
        s.Command( command );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Touch" );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Touchpad pinch" );

        s.Command( command );
        s.Send( new TouchpadPinchStarted( 0, new( 300, 400 ), 2 ) );
        Assert.True( s.App.IsViewGestureActive );
        s.Send( new TouchpadPinchEnded( 0, false ) );
        s.Command( command );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Touch" );

        s.Command( command );
        s.Send( new TouchFrame( 0, 1, 0, [new( 1, TouchSurfaceIdentity, new( 300, 400 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
        s.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        s.Command( command );
        Assert.Contains( Rows( s ), row => row.Label == "Touch" );
        Assert.Contains( Rows( s ), row => row.Label == "One finger" && row.Detail == "Draws, and taps buttons" );
        Assert.Contains( Rows( s ), row => row.Detail ==
            "Turn on Two-finger gestures in Settings › Drawing › Tablet and touch to pinch, move and tap." );
        Assert.DoesNotContain( Rows( s ), row => row.Label == "Pinch" );
        Assert.Equal( "Touchpad pinch", TouchRows( s ).Last( row => row.Kind == WidgetKind.HelpGesture ).Label );
        s.Command( command );
        s.App.Suspend( );
        s.Command( command );
        Assert.Contains( Rows( s ), row => row.Label == "Touch" );
    }

    [Theory]
    [InlineData( FingerDrawing.Always, true, "Draws, and taps buttons" )]
    [InlineData( FingerDrawing.UnlessPenNearby, true, "Draws, and taps buttons" )]
    [InlineData( FingerDrawing.Never, true, "Moves the view, and taps buttons" )]
    [InlineData( FingerDrawing.Always, false, "Draws, and taps buttons" )]
    [InlineData( FingerDrawing.UnlessPenNearby, false, "Draws, and taps buttons" )]
    [InlineData( FingerDrawing.Never, false, "Taps buttons" )]
    public void BothHelpFormsFollowFingerDrawingAndGestureSettings( FingerDrawing drawing, bool gestures, string expected )
    {
        foreach ( var quick in new[] { false, true } )
        {
            var config = new AppConfig { Touch = new( ) { Gestures = true, FingerDrawing = drawing } };
            var s = Scenario.Start( config, size: new( 1280, 1000 ) );
            s.Send( new TouchFrame( 0, 1, 0, [new( 1, TouchSurfaceIdentity, new( 300, 400 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
            s.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
            s.App.ApplyConfiguration( config with { Touch = config.Touch with { Gestures = gestures } } );
            s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );

            Assert.Contains( Rows( s ), row => row.Label == "One finger" && row.Detail == expected );
            Assert.Equal( gestures, Rows( s ).Any( row => row.Label == "Pinch" && row.Detail == "Zoom" ) );
            Assert.Equal( gestures, Rows( s ).Any( row => row.Label == "Long-press" && row.Detail == "Open the menu" ) );
            Assert.Equal( gestures, Rows( s ).Any( row => row.Label == "Two-finger drag" && row.Detail == "Move the view; on a board, move the board" ) );
            Assert.Equal( gestures, Rows( s ).Any( row => row.Label == "Two-finger tap" && row.Detail == "Undo" ) );
            Assert.DoesNotContain( Rows( s ), row => row.Label == "Three-finger tap" );
            Assert.Equal( !gestures, Rows( s ).Any( row => row.Detail?.StartsWith( "Turn on Two-finger", StringComparison.Ordinal ) == true ) );
        }
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void TapRowsFollowTheirSwitchesAndReloadWhileHelpIsOpen( bool undo, bool redo )
    {
        foreach ( var quick in new[] { false, true } )
        {
            var config = new AppConfig { Touch = new( ) { Gestures = true } };
            var s = Scenario.Start( config, size: new( 1280, 1000 ) );
            s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
            s.App.ApplyConfiguration( config with { Touch = config.Touch with { TwoFingerTapUndo = undo, ThreeFingerTapRedo = redo } } );

            Assert.Equal( undo, Rows( s ).Any( row => row.Label == "Two-finger tap" && row.Detail == "Undo" ) );
            Assert.Equal( redo, Rows( s ).Any( row => row.Label == "Three-finger tap" && row.Detail == "Redo" ) );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ChineseHelpUsesChineseGesturesActionsAndCommandCaptions( bool quick )
    {
        var config = new AppConfig { Touch = new( ) { Gestures = true, ThreeFingerTapRedo = true, FingerDrawing = FingerDrawing.Never } };
        var s = Scenario.Start( config, size: new( 1280, 1000 ), uiText: UiText.SimplifiedChinese );
        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        Assert.Contains( Rows( s ), row => row.Label == "触摸" );
        Assert.Contains( Rows( s ), row => row.Label == "单指" && row.Detail == "移动视图和轻点按钮" );
        Assert.Contains( Rows( s ), row => row.Label == "触控板捏合" && row.Detail == "缩放" );
        Assert.Contains( Rows( s ), row => row.Label == "双指捏合" && row.Detail == "缩放" );
        Assert.Contains( Rows( s ), row => row.Label == "长按" && row.Detail == "打开菜单" );
        Assert.Contains( Rows( s ), row => row.Label == "双指拖动" && row.Detail == "移动视图；在画板上移动画板" );
        Assert.Contains( Rows( s ), row => row.Label == "双指轻点" && row.Detail == "撤销" );
        Assert.Contains( Rows( s ), row => row.Label == "三指轻点" && row.Detail == "重做" );
        Assert.Equal( "触控板捏合", TouchRows( s ).Last( row => row.Kind == WidgetKind.HelpGesture ).Label );
    }

    [Theory]
    [InlineData( false, false, false )]
    [InlineData( false, false, true )]
    [InlineData( false, true, false )]
    [InlineData( false, true, true )]
    [InlineData( true, false, false )]
    [InlineData( true, false, true )]
    [InlineData( true, true, false )]
    [InlineData( true, true, true )]
    public void RelevantTouchSectionKeepsTouchpadPinchLastAndFollowsItsSetting( bool quick, bool gestures, bool enabled )
    {
        var config = new AppConfig { Touch = new( ) { Gestures = gestures, TouchpadPinch = enabled, ThreeFingerTapRedo = true } };
        var s = Scenario.Start( config, size: new( 1280, 1000 ) );
        if ( !gestures )
        {
            s.Send( new TouchFrame( 0, 1, 0, [new( 1, TouchSurfaceIdentity, new( 300, 400 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
            s.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        }

        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        Assert.Contains( Rows( s ), row => row.Label == "Touch" );
        Assert.Equal( enabled, Rows( s ).Any( row => row.Label == "Touchpad pinch" && row.Detail == "Zoom" ) );
        if ( enabled )
        {
            Assert.Equal( "Touchpad pinch", TouchRows( s ).Last( row => row.Kind == WidgetKind.HelpGesture ).Label );
        }

        s.App.ApplyConfiguration( config with { Touch = config.Touch with { TouchpadPinch = !enabled } } );
        Assert.Equal( !enabled, Rows( s ).Any( row => row.Label == "Touchpad pinch" && row.Detail == "Zoom" ) );
        if ( !enabled )
        {
            Assert.Equal( "Touchpad pinch", TouchRows( s ).Last( row => row.Kind == WidgetKind.HelpGesture ).Label );
        }
    }

    private static IEnumerable<WidgetVisual> TouchRows( Scenario s ) => Rows( s )
        .Where( row => s.App.UiText.CommandPanel.Touch.Values.Contains( row.Label ) );

    private static WidgetVisual[] Rows( Scenario s ) => s.App
        .Build( )
        .Where( node => node.Key.Owner == "help:row" )
        .Select( node => Assert.IsType<WidgetVisual>( node.Payload ) )
        .ToArray( );
}
