using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's Pen feel: its chip on the freehand pens' style row and the popover that sets smoothing and shape detection.</summary>
public sealed class PenFeelTests
{
    [Fact]
    public void AGuardedHoldOnlySuppressesRepeatsOfItsOwnChord( )
    {
        var config = new AppConfig( );
        var s = Open( Scenario
            .Start( config with { Keybindings = config.Keybindings.SetItem( new( "present.toggle-quick-help" ), ["Ctrl+Alt+ArrowRight"] ) },
                size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode ) );

        var feel = Feel( s );
        var bar = PenFeelLayout.Bar( feel.Panel, 0, 4, feel.Meters[0].Bars ).Center;

        s
            .Press( bar.X, bar.Y )
            .Key( "Ctrl+Alt+ArrowRight" )
            .Key( "Ctrl+Alt+ArrowRight", repeat: true );

        Assert.Equal( 5, s.Session.Tools.SmoothingPasses );
        Assert.True( s.App.Router.ButtonsHeld );
        Assert.Contains( "pen-feel", s.Surfaces );
        s.Key( "Ctrl+ArrowRight", repeat: true );
        Assert.Equal( 6, s.Session.Tools.SmoothingPasses );
        Assert.True( s.App.Router.ButtonsHeld );
        Assert.Contains( "pen-feel", s.Surfaces );
        s
            .Key( "Ctrl+ArrowRight", pressed: false )
            .Release( )
            .Key( "Ctrl+Alt+ArrowRight" );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
    }

    [Theory]
    [InlineData( "present.toggle-status-bar", "Ctrl+Alt+ArrowRight", 6 )]
    [InlineData( "present.toggle-status-bar", "Ctrl+Alt+ArrowLeft", 0 )]
    [InlineData( "present.toggle-stroke-halo", "Ctrl+Alt+ArrowRight", 6 )]
    [InlineData( "present.toggle-stroke-halo", "Ctrl+Alt+ArrowLeft", 0 )]
    public void NavigationKeepsItsRepeatsWhenAnotherCommandOwnsTheChord( string id, string chord, int expected )
    {
        var config = new AppConfig( );
        var s = Open( Scenario
            .Start( config with { Keybindings = config.Keybindings.SetItem( new( id ), [chord] ) }, size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode ) );

        var status = s.App.State.Config.Overlay.ShowStatusBar;
        var halo = s.App.State.StrokeHalo;
        s
            .Key( chord )
            .Key( chord, repeat: true )
            .Key( chord, repeat: true );

        Assert.Equal( expected, s.Session.Tools.SmoothingPasses );
        Assert.Equal( expected, s.App.State.Config.Drawing.SmoothingPasses );
        Assert.Equal( status, s.App.State.Config.Overlay.ShowStatusBar );
        Assert.Equal( halo, s.App.State.StrokeHalo );
        Assert.Contains( "pen-feel", s.Surfaces );
        s
            .Key( chord, pressed: false )
            .Key( TestKeys.Escape )
            .Key( chord );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.Equal( id == "present.toggle-stroke-halo", halo != s.App.State.StrokeHalo );
        Assert.Equal( id == "present.toggle-status-bar" ? !status : status, s.App.State.StatusVisible );
    }

    [Theory]
    [InlineData( TestKeys.ShiftF1 )]
    [InlineData( TestKeys.CtrlAltJ )]
    public void RefusedShortcutsKeepThePopoverDuringAPointerPress( string chord )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "boards.duplicate-board" ), ["Ctrl+Alt+J"] ) };
        var s = Open( Scenario
            .Start( config, size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleWhiteboard ) );

        var feel = Feel( s );
        var bar = PenFeelLayout.Bar( feel.Panel, 0, 4, feel.Meters[0].Bars ).Center;

        s
            .Press( bar.X, bar.Y )
            .Key( chord );

        Assert.Contains( "pen-feel", s.Surfaces );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        Assert.Equal( 5, s.Session.Tools.SmoothingPasses );
        s
            .Release( )
            .Key( chord );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.True( s.Surfaces.Contains( TestSurfaceNames.Help ) || s.Session.Document.ActiveBoard.Name == "Whiteboard (copy)" );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode, true, false )]
    [InlineData( CommandNames.ToggleShapePen, true, true )]
    [InlineData( CommandNames.EnterHighlighterMode, true, false )]
    [InlineData( CommandNames.EnterRectangleMode, false, true )]
    public void TheChipFollowsTheSlidersOfTheFreehandPensAndFillFollowsIt( string tool, bool feel, bool fill )
    {
        var owners = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( tool )
            .App.Build( )
            .Select( node => node.Key.Owner )
            .Where( owner => owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .ToList( );

        Assert.Equal( feel, owners.Contains( "toolbar:pen-feel" ) );
        Assert.Equal( fill, owners.Contains( "toolbar:fill" ) );
        if ( feel && fill )
        {
            Assert.True( owners.IndexOf( "toolbar:opacity" ) < owners.IndexOf( "toolbar:pen-feel" ) &&
                         owners.IndexOf( "toolbar:pen-feel" ) < owners.IndexOf( "toolbar:fill" ) );
        }
    }

    [Fact]
    public void TheChipsTooltipSaysEachLevel( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.ToggleShapePen );

        Assert.Equal( "Smoothing: Medium · Shape detection: Forgiving (click to adjust)", Hint( s ) );
        Assert.Equal( "Smoothing: Medium (click to adjust)", Hint( s.Command( CommandNames.EnterPenMode ) ) );
    }

    /// <summary>
    /// Bar n sets level n for this session's pens and the config new sessions start from, and the round stop before the bars sets Off:
    /// every level is one click, and clicking the current one keeps it.
    /// </summary>
    [Fact]
    public void EachStopSetsExactlyItsLevelAndOffIsOneClick( )
    {
        var s = Open( "enter_pen_mode" );
        Assert.Equal( "pen-feel", s.Surfaces.Last( ) );
        Assert.True( Chip( s )
            .Checked );

        Click( s, 0, 4 );
        Assert.Equal( 5, s.App.State.Session.Tools.SmoothingPasses );
        Assert.Equal( 5, s.App.State.Config.Drawing.SmoothingPasses );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration { Config.Drawing.SmoothingPasses: 5 } );
        Assert.Equal( ("Stronger", "Rounds off small corners too", 5), Meter( s, 0 ) );

        Click( s, 0, 4 );
        Assert.Equal( 5, s.App.State.Session.Tools.SmoothingPasses );
        Off( s, 0 );
        Assert.Equal( 0, s.App.State.Session.Tools.SmoothingPasses );
        Assert.Equal( ("Off", "Strokes stay exactly as drawn", 0), Meter( s, 0 ) );
        Click( s, 0, 0 );
        Assert.Equal( 1, s.App.State.Session.Tools.SmoothingPasses );
        Assert.Contains( "pen-feel", s.Surfaces );
    }

    [Fact]
    public void ShapeDetectionShowsOnlyForTheShapePenAndIsSaved( )
    {
        Assert.Single( Feel( Open( "enter_pen_mode" ) )
            .Meters );

        var s = Open( "toggle_shape_pen" );

        Click( s, 1, 0 );

        Assert.Equal( 1, s.App.State.Config.Drawing.RecognitionSensitivity );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration { Config.Drawing.RecognitionSensitivity: 1 } );
        Assert.Equal( ("Careful", "Clean strokes become shapes", 1), Meter( s, 1 ) );
        Assert.Equal( 3, s.App.State.Session.Tools.SmoothingPasses );

        Off( s, 1 );
        Assert.Equal( ("Precise", "Only near-perfect strokes become shapes", 0), Meter( s, 1 ) );
    }

    [Fact]
    public void TheWheelOverASettingAndTheArrowKeysStepIt( )
    {
        var s = Open( "toggle_shape_pen" );
        var feel = Feel( s );
        var smoothing = PenFeelLayout.Section( feel.Panel, 0 ).Center;

        var detection = PenFeelLayout.Section( feel.Panel, 1 ).Center;

        s.Send( new Scrolled( 1, smoothing, ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.None ) );
        Assert.Equal( 4, s.App.State.Session.Tools.SmoothingPasses );
        s.Send( new Scrolled( 2, detection, ScrollAxis.Vertical, -1, ScrollSource.Wheel, Modifiers.None ) );
        Assert.Equal( 2, s.App.State.Config.Drawing.RecognitionSensitivity );

        s.Key( TestKeys.Right );
        Assert.Equal( 3, s.App.State.Config.Drawing.RecognitionSensitivity );
        Click( s, 0, 0 )
            .Key( TestKeys.Left );

        Assert.Equal( 0, s.App.State.Session.Tools.SmoothingPasses );
    }

    [Fact]
    public void EscapeOrAPressOutsideClosesItAndThatPressDrawsNothing( )
    {
        var s = Open( "enter_pen_mode" )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.False( Chip( s )
            .Checked );

        Open( s )
            .Press( 300, 400 )
            .Move( 360, 460 )
            .Release( );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ClickingTheChipAgainClosesIt( )
    {
        var s = Open( "enter_pen_mode" );

        Open( s );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
    }

    /// <summary>As in Wayscriber, another key closes the popover and still runs as a shortcut.</summary>
    [Fact]
    public void AnotherKeyClosesItAndStillRunsItsShortcut( )
    {
        var s = Open( "enter_pen_mode" )
            .Key( TestKeys.S );

        Assert.DoesNotContain( "pen-feel", s.Surfaces );
        Assert.Equal( Tool.ShapePen, s.App.State.Session.Tools.CurrentTool );
    }

    /// <summary>The preview runs the smoothing strokes use: Off keeps the raw line's points, Maximum moves them.</summary>
    [Fact]
    public void ThePreviewIsTheNextStrokesSmoothing( )
    {
        Assert.Equal( 110, PenFeel.RawPreview.Length );
        Assert.All( PenFeel.SmoothedPreviews[0], point => Assert.Contains( point, PenFeel.RawPreview ) );
        Assert.DoesNotContain( PenFeel
            .SmoothedPreviews[6]
            .Skip( 1 )
            .SkipLast( 1 ), point => PenFeel.RawPreview.Contains( point ) );

        Assert.All( PenFeel.RawPreview, point => Assert.True( point is { X: >= 0 and <= PenFeelLayout.Column, Y: >= 0 and <= 48 } ) );
    }

    private static Scenario Open( string tool ) => Open( Scenario
        .Start( size: new( 1920, 1080 ) )
        .Command( tool ) );

    private static Scenario Open( Scenario s )
    {
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;

        return s
            .Press( chip.X, chip.Y )
            .Release( );
    }

    private static PenFeelVisual Feel( Scenario s ) => Assert.IsType<PenFeelVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == "pen-feel" )
        .Payload );

    private static Scenario Click( Scenario s, int section, int bar )
    {
        var feel = Feel( s );
        var center = PenFeelLayout.Bar( feel.Panel, section, bar, feel.Meters[section].Bars ).Center;

        return s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static Scenario Off( Scenario s, int section )
    {
        var stop = PenFeelLayout.Stop( Feel( s )
                .Panel, section ).Center;

        return s
            .Press( stop.X, stop.Y )
            .Release( );
    }

    private static (string Level, string Hint, int Lit) Meter( Scenario s, int section )
    {
        var meter = Feel( s )
            .Meters[section];

        return (meter.Level, meter.Hint, meter.Lit);
    }

    private static WidgetVisual Chip( Scenario s ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" )
            .Payload );

    private static string? Hint( Scenario s )
    {
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;

        s
            .Move( chip.X, chip.Y )
            .Advance( 300 );

        return (s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tooltip" )
            .Payload as WidgetVisual)?.Label;
    }
}
