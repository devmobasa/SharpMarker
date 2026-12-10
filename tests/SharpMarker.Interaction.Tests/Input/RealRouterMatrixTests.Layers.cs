using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Who gets an input besides the surfaces the router walks, one row for each layer and each check that cuts across them: passthrough's
/// drop, a side button taken as its key, a playback, the tour's Shift+Escape, repeat ownership, the Help and typing gates, Busy, forwarded
/// shortcuts, the tour's background answer and the drag-tool badge. Each row is written against the overlay as a user drives it.
/// </summary>
public sealed partial class RealRouterMatrixTests
{
    private const string Thicker = "=";

    private const string Thinner = "-";

    private const string ReplayBar = "replay-bar";

    private const string BadgeKey = "Ctrl+Alt+B";

    private const string Yes = "Y";

    private const string HeldEraser = "StylusSecondary";

    private static readonly Size2 Wide = new( 1280, 800 );

    [Theory]
    [InlineData( "key" )]
    [InlineData( "scroll" )]
    [InlineData( "press" )]
    public void PassthroughDropsInputAwayFromItsChipBeforeAnySurfaceOrShortcut( string family )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.True( s.App.Passthrough );

        var width = PenWidth( s );
        var delivered = Observe( s );
        InputEvent input = family switch
        {
            "key" => new KeyEvent( 0, KeyCode.Equal, "", true, false, Modifiers.None ),
            "scroll" => new Scrolled( 0, new( 500, 400 ), ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.None ),
            _ => new PointerButton( 0, new( 500, 400 ), MouseButton.Left, true, Modifiers.None )
        };

        s.Send( input );

        Assert.DoesNotContain( delivered, item => ReferenceEquals( item.Input, input ) );
        Assert.Equal( width, PenWidth( s ) );
        Assert.Null( s.App.Router.Captured );
    }

    [Fact]
    public void ASideButtonReachesTheSurfacesAsItsKeyAndNeverAsAPress( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "edit.undo" ), ["MouseBack"] ) };
        var s = Scenario
            .StartCanvas( config )
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        var delivered = Observe( s );
        s
            .Press( 300, 300, button: MouseButton.Back )
            .Release( button: MouseButton.Back );

        Assert.Empty( s.Scene.Shapes );
        Assert.DoesNotContain( delivered, item => item.Input is PointerButton );
        Assert.Null( s.App.Router.Captured );
    }

    [Theory]
    [InlineData( "repeat" )]
    [InlineData( "key" )]
    [InlineData( "press" )]
    [InlineData( "scroll" )]
    public void AOneWayPlaybackSwallowsRepeatsAndStopsOnAFreshInputThatNoSurfaceSees( string family )
    {
        var s = Played( );
        var width = PenWidth( s );
        Assert.Equal( 2, s.Scene.Shapes.Length );

        switch ( family )
        {
            case "repeat":
                s.Key( Thicker, repeat: true );

                break;
            case "key":
                s.Key( Thinner );

                break;
            case "press":
                s.Press( 500, 400 );

                break;
            default:
                s.Scroll( 1 );

                break;
        }

        Assert.Equal( width, PenWidth( s ) );
        Assert.Null( s.App.Router.Captured );
        s.Advance( 600 );

        if ( family == "repeat" )
        {
            Assert.Single( s.Scene.Shapes );
            Assert.NotEqual( "Playback stopped", s.App.State.Notices.Text );
        }
        else
        {
            Assert.Equal( 2, s.Scene.Shapes.Length );
            Assert.Equal( "Playback stopped", s.App.State.Notices.Text );
        }
    }

    [Theory]
    [InlineData( "press" )]
    [InlineData( "scroll" )]
    public void AReplayClosesOnAPressAwayFromItsBarAndKeepsAScrollFromTheCanvas( string family )
    {
        var s = Played( CommandNames.ReplayDrawing );
        var width = PenWidth( s );
        Assert.Contains( ReplayBar, s.Surfaces );

        if ( family == "press" )
        {
            s
                .Press( 500, 400 )
                .Release( );

            Assert.DoesNotContain( ReplayBar, s.Surfaces );
        }
        else
        {
            s.Scroll( 1 );
            Assert.Contains( ReplayBar, s.Surfaces );
        }

        Assert.Equal( 3, s.Scene.Shapes.Length );
        Assert.Equal( width, PenWidth( s ) );
    }

    [Theory]
    [InlineData( "stroke" )]
    [InlineData( "typing" )]
    [InlineData( "playback" )]
    public void ShiftEscapeSkipsTheTourBeforeTheCaptureTheTextOrAPlaybackSeesIt( string state )
    {
        var s = Scenario.Start( size: Wide );
        s.App.ConfigureOnboarding( new( ) { Step = 2 } );
        switch ( state )
        {
            case "stroke":
                s
                    .Press( 300, 500 )
                    .Move( 340, 520 );

                break;
            case "typing":
                s
                    .Command( CommandNames.EnterTextMode )
                    .Press( 300, 500 )
                    .Release( )
                    .Text( "note" );

                break;
            default:
                Stroke( s, 0 );
                Stroke( s, 1 );
                s.Command( CommandNames.UndoAllDelayed );

                break;
        }

        Assert.NotNull( TourCard( s ) );
        var captured = s.App.Router.Captured;

        s.Key( TestKeys.ShiftEscape );

        Assert.Null( TourCard( s ) );
        Assert.Equal( TourProgress.Skipped, s
            .Effects.OfType<SaveOnboarding>( )
            .Last( )
            .Document.Tour );

        Assert.Equal( captured, s.App.Router.Captured );
        if ( state == "stroke" )
        {
            s
                .Move( 380, 540 )
                .Release( );

            Assert.Single( s.Scene.Shapes );
        }
        else if ( state == "typing" )
        {
            Assert.Equal( "note", s.App.Router.TextInput?.Text );
        }
        else
        {
            s.Advance( 2000 );
            Assert.Equal( 2, s.Scene.Shapes.Length );
        }
    }

    [Fact]
    public void ARepeatGoesOnlyToTheSurfaceThatOwnedItsPress( )
    {
        var s = Scenario.Start( );
        var width = PenWidth( s );
        s.Key( Thicker );
        var pressed = PenWidth( s );
        s.Key( Thicker, repeat: true );
        var repeated = PenWidth( s );

        Assert.True( pressed > width );
        Assert.True( repeated > pressed );

        s.Command( CommandNames.ToggleHelp );
        s.Key( Thicker, repeat: true );

        Assert.Equal( repeated, PenWidth( s ) );
        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
    }

    [Fact]
    public void HelpRunsOnlyTheShortcutsMarkedForItAndKeepsTheOthersFromTheCanvas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleHelp );

        var width = PenWidth( s );

        Assert.True( s.App.Handle( new KeyEvent( 0, KeyCode.Equal, "", true, false, Modifiers.None ) ).Handled );
        Assert.Equal( width, PenWidth( s ) );
        Assert.True( s.App.ExecuteShortcut( CommandNames.IncreaseThickness ).Handled );
        Assert.Equal( width, PenWidth( s ) );
        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );

        s.Key( TestKeys.F11 );

        Assert.Contains( s.Effects, effect => effect is LaunchConfigurator );
    }

    [Fact]
    public void TypingRunsOnlyTheShortcutsMarkedForTextAndKeepsTheOthersFromTheCanvas( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hi" );

        Assert.True( s.App.Handle( new KeyEvent( 0, KeyCode.K, "", true, false, Modifiers.Ctrl ) ).Handled );
        Assert.True( s.App.ExecuteShortcut( CommandNames.OpenCommandPalette ).Handled );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );

        s.Key( TestKeys.CtrlAltEqual );

        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.Equal( "hi", s.App.Router.TextInput?.Text );
    }

    [Theory]
    [InlineData( "prompt" )]
    [InlineData( "peek" )]
    public void ThePanelShortcutsAreBusyUnderAPanelThatHoldsTheScreen( string panel )
    {
        var s = Scenario.Start( );
        Assert.True( s.App.Availability( CommandNames.ToggleQuickHelp ).Available );

        if ( panel == "prompt" )
        {
            s.Command( CommandNames.SaveStylePreset );
        }
        else
        {
            s.Key( TestKeys.F3 );
            Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
        }

        Assert.Equal( RefusalReason.Busy, s.App.Availability( CommandNames.ToggleQuickHelp ).Reason );
    }

    [Fact]
    public void AForwardedShortcutRunsThroughTheRadialMenuAndAnyOtherKeyClosesItFirst( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "present.toggle-floating-badge" ), [BadgeKey] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleRadialMenu );

        var badge = s.App.Widgets.IsChecked( CommandNames.ToggleFloatingBadge );
        var width = PenWidth( s );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );

        s.Key( BadgeKey );

        Assert.NotEqual( badge, s.App.Widgets.IsChecked( CommandNames.ToggleFloatingBadge ) );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );

        s.Key( Thicker );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.True( PenWidth( s ) > width );
    }

    [Theory]
    [InlineData( "radial" )]
    [InlineData( "eraser" )]
    public void TheToursBackgroundAnswerTakesNoKeyARadialMenuRoutesAgainOrAHeldEraserHolds( string state )
    {
        var s = Scenario.Start( size: Wide );
        s.Effects.AddRange( s.App.ConfigureOnboarding( new( ) { Step = 5 }, offerBackground: true ).Effects );
        Assert.NotNull( TourCard( s ) );

        if ( state == "radial" )
        {
            s.Command( CommandNames.ToggleRadialMenu );
        }
        else
        {
            s.Key( HeldEraser );
        }

        s
            .Key( Yes )
            .Key( Yes, pressed: false );

        Assert.Empty( s.Effects.OfType<SetupBackgroundMode>( ) );
        Assert.NotNull( TourCard( s ) );

        if ( state == "eraser" )
        {
            s.Key( HeldEraser, pressed: false );
        }

        s.Key( Yes );

        Assert.Single( s.Effects.OfType<SetupBackgroundMode>( ) );
    }

    [Theory]
    [InlineData( "modal" )]
    [InlineData( "typing" )]
    [InlineData( "toolbar" )]
    [InlineData( "pressed" )]
    public void TheDragToolBadgeShowsOnlyWhileTheCanvasOwnsThePointer( string owner )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: Wide )
            .Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

        Assert.NotNull( DragBadge( s ) );

        switch ( owner )
        {
            case "modal":
                s.Command( CommandNames.ToggleHelp );

                break;
            case "typing":
                s
                    .Command( CommandNames.EnterTextMode )
                    .Press( 600, 450 )
                    .Release( )
                    .Text( "hello" )
                    .Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

                break;
            case "toolbar":
                var toolbar = s
                    .App.Build( )
                    .First( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).Bounds;

                s.Move( toolbar.Center.X, toolbar.Center.Y, Modifiers.Ctrl | Modifiers.Shift );

                break;
            default:
                s.Press( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

                break;
        }

        Assert.Null( DragBadge( s ) );
    }

    /// <summary>Three strokes, "=" pressed and held, then a playback one step in.</summary>
    private static Scenario Played( string command = CommandNames.UndoAllDelayed )
    {
        var s = Scenario.StartCanvas( new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } } );
        for ( var index = 0; index < 3; index++ )
        {
            Stroke( s, index );
        }

        s.Key( Thicker );
        s
            .Command( command )
            .Advance( 600 );

        return s;
    }

    private static void Stroke( Scenario s, int index ) => s
        .Press( 100 + index * 60, 100 )
        .Move( 140 + index * 60, 160 )
        .Release( );

    private static float PenWidth( Scenario s ) => s.Session.Tools.Styles[Tool.Pen].Width;

    private static TourCardVisual? TourCard( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<TourCardVisual>( )
        .SingleOrDefault( );

    private static DisplayNode? DragBadge( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Key.Owner == "drag-tool:badge" );
}
