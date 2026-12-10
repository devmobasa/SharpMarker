using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The stages of a real recording: said what it is, started, running with the chrome out of the video, and saved.</summary>
public sealed partial class ScreenRecordingTests
{
    private const string Warning = "Everything on screen is recorded. Cover private content before it appears. Press Escape to stop and save.";

    [Fact]
    public void TheRecordingKeepsInkWithoutOverlayControls( )
    {
        var s = Recording( );
        s.Press( 100, 200 ).Move( 300, 260 ).Release( );
        s.Command( CommandNames.OpenCommandPalette );

        Assert.Single( s.Scene.Shapes );
        Assert.Null( Label( s, "● 00:00" ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual );
        Assert.Contains( s.App.Build( ), node => node.Key.Layer == NodeLayer.Document );
    }

    [Fact]
    public void EscapeStopsAndSavesTheRecordingFromTheCanvas( )
    {
        var s = Recording( );

        s.Key( "Escape" );

        Assert.False( Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) ).Recover );
        Assert.Equal( RecordingPhase.Finishing, s.App.State.Recording );
    }

    [Fact]
    public void TheRecordingShowsTypedInkWithoutTheTextEditorFrame( )
    {
        var s = Recording( ).Command( CommandNames.EnterTextMode );
        s.Press( 300, 300 ).Release( ).Text( "note" );

        var frame = s.App.Build( );

        Assert.Contains( frame, node => node.Payload is Domain.TextShape { Text: "note" } );
        Assert.DoesNotContain( frame, node => node.Payload is TextFrameVisual or WidgetVisual );
    }

    [Fact]
    public void TheRecordingShowsARectangleInProgressWithoutItsSizeBadge( )
    {
        var s = Recording( ).Command( CommandNames.EnterRectangleMode );

        s.Press( 100, 100 ).Move( 220, 180 );

        var frame = s.App.Build( );
        Assert.Contains( frame, node => node.Payload is Domain.RectangleShape );
        Assert.DoesNotContain( frame, node => node.Payload is SizeBadgeVisual );
    }

    [Fact]
    public void TheRecordingShowsPenInkBeforeTheStrokeEnds( )
    {
        var s = Recording( );

        s.Press( 100, 100 ).Move( 220, 180 );

        Assert.Contains( s.App.Build( ), node => node.Payload is InkVisual );
    }

    /// <summary>Before anything records, it says what a recording keeps: a redaction drawn later cannot take it back.</summary>
    [Fact]
    public void RecordScreenSaysWhatItKeepsBeforeStarting( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );

        Assert.NotNull( Label( s, Warning ) );
        Assert.Empty( s.Effects.OfType<StartScreenRecording>( ) );
    }

    [Fact]
    public void EscapeOrCancelStartsNothing( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );

        s.Key( "Escape" );

        Assert.Null( Label( s, Warning ) );
        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.Empty( s.Effects.OfType<StartScreenRecording>( ) );

        s.Command( CommandNames.RecordScreen );
        Click( s, "Cancel" );

        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
    }

    [Fact]
    public void StartAsksTheRecorderAndWaitsForTheFirstFrame( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );

        Click( s, "Start" );

        Assert.Single( s.Effects.OfType<StartScreenRecording>( ) );
        Assert.Equal( RecordingPhase.Starting, s.App.State.Recording );
        Assert.Equal( "The recording is starting or saving", s.App.Availability( CommandNames.RecordScreen ).Text );
    }

    /// <summary>All that shows goes in the video, so chrome and notices stay hidden.</summary>
    [Fact]
    public void WhileRecordingChromeAndNoticesStayHidden( )
    {
        var s = Recording( );

        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar", StringComparison.Ordinal ) );
        Assert.Null( Label( s, "● 00:00" ) );

        s.App.Tell( "Should not show" );

        Assert.NotEqual( "Should not show", s.App.State.Notices.Text );
    }

    [Fact]
    public void DrawingStillWorksWhileRecording( )
    {
        var s = Recording( );

        s.Press( 100, 200 ).Move( 300, 260 ).Release( );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void TheCommandStopsItToo( )
    {
        var s = Recording( ).Command( CommandNames.RecordScreen );

        Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) );
    }

    [Fact]
    public void SavingEndsTheRecordingAndSaysSo( )
    {
        var s = Recording( ).Command( CommandNames.RecordScreen );
        var finish = Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) );

        s.Complete( finish, new OperationMessage( "Saved take.mp4" ) );

        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( "Saved take.mp4", s.App.State.Notices.Text );
    }

    /// <summary>A recorder that ends by itself still has its take saved. The chrome stays away until then, as the recorder may still be capturing.</summary>
    [Fact]
    public void ARecorderThatStopsByItselfIsSaved( )
    {
        var s = Recording( );

        var outcome = s.App.RecordingEnded( Start( s ) );

        Assert.Single( outcome.Effects.OfType<FinishScreenRecording>( ) );
        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
    }

    [Fact]
    public void AFailedStartPutsEverythingBack( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );
        Click( s, "Start" );
        var start = Assert.Single( s.Effects.OfType<StartScreenRecording>( ) );

        s.Complete( start, OperationCompletion<RecordingBegun>.Failed( "Install gpu-screen-recorder to record the screen" ) );

        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( "Install gpu-screen-recorder to record the screen", s.App.State.Notices.Text );
    }

    /// <summary>Hiding the overlay does not stop a recording, and it keeps recording clean when it comes back.</summary>
    [Fact]
    public void HidingTheOverlayKeepsTheRecording( )
    {
        var s = Recording( );

        s.App.Suspend( );

        Assert.Equal( RecordingPhase.Recording, s.App.State.Recording );
        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
        Assert.Null( Label( s, "● 00:00" ) );
    }

    [Fact]
    public void AnUnfinishedRecordingIsOfferedBackOrDiscarded( )
    {
        var s = Scenario.StartCanvas( );

        Assert.Equal( "No unfinished recording", s.App.Availability( CommandNames.RecoverRecording ).Text );

        s.App.RecordingFound( );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Recover" } );
        Assert.True( s.App.Availability( CommandNames.DiscardRecording ).Available );

        s.Command( CommandNames.RecoverRecording );

        Assert.True( Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) ).Recover );
        Assert.False( s.App.State.UnfinishedRecording );
    }

    [Fact]
    public void DiscardDeletesWhatACrashLeft( )
    {
        var s = Scenario.StartCanvas( );
        s.App.RecordingFound( );

        s.Command( CommandNames.DiscardRecording );

        Assert.Empty( s.Effects.OfType<DiscardScreenRecording>( ) );
        Click( s, "Delete" );

        Assert.Single( s.Effects.OfType<DiscardScreenRecording>( ) );
        Assert.False( s.App.State.UnfinishedRecording );
    }

    /// <summary>The overlay comes back while the recorder runs, so the chrome goes first and no notice is left showing.</summary>
    [Fact]
    public void TheChromeGoesBeforeTheRecorderStarts( )
    {
        var s = Scenario.Start( ).Command( CommandNames.RecordScreen );
        s.App.Tell( "A notice left showing" );

        Click( s, "Start" );

        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
        Assert.Null( s.App.State.Notices.Text );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar", StringComparison.Ordinal ) );
    }

    /// <summary>The desktop asks which screen, so the overlay must not be in the way.</summary>
    [Fact]
    public void TheOverlayStepsAsideForTheChooser( )
    {
        Assert.True( new StartScreenRecording( new( 1 ), false ).Choosing );
    }

    /// <summary>What a crash left lies beside the take under way, so it waits until that is over.</summary>
    [Theory]
    [InlineData( CommandNames.RecoverRecording )]
    [InlineData( CommandNames.DiscardRecording )]
    public void WhatACrashLeftWaitsForTheRecordingInProgress( string command )
    {
        var s = Recording( );
        s.App.RecordingFound( );

        Assert.Equal( "The recording is starting or saving", s.App.Availability( command ).Text );

        s.Command( command );

        Assert.Empty( s.Effects.OfType<DiscardScreenRecording>( ) );
        Assert.Empty( s.Effects.OfType<FinishScreenRecording>( ) );
    }

    /// <summary>Hiding the overlay gives up a start: its completion no longer counts, so the recorder is ended here, and then the next can start.</summary>
    [Fact]
    public void HidingTheOverlayGivesUpAStart( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );
        Click( s, "Start" );

        var outcome = s.App.Suspend( );

        Assert.Single( outcome.Effects.OfType<AbandonScreenRecording>( ) );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.False( s.App.Availability( CommandNames.RecordScreen ).Available );

        s.App.RecordingAbandoned( );

        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.True( s.App.Availability( CommandNames.RecordScreen ).Available );
    }

    /// <summary>An export holds the overlay, so a start is refused. Nothing must stay as if it were starting, as no completion will come.</summary>
    [Fact]
    public void ARefusedStartChangesNothing( )
    {
        var s = Scenario.StartCanvas( );
        s.Press( 100, 200 ).Move( 300, 260 ).Release( );
        s.Command( CommandNames.SaveCanvasPng ).Command( CommandNames.RecordScreen );

        Click( s, "Start" );

        Assert.Empty( s.Effects.OfType<StartScreenRecording>( ) );
        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
    }

    /// <summary>A recorder can end after its first frame, before its start completes. It must not then show as running with nothing behind it.</summary>
    [Fact]
    public void ARecorderThatEndsDuringItsStartIsSaved( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );
        Click( s, "Start" );

        s.App.RecordingEnded( Start( s ) );
        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );

        Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) );
        Assert.Equal( RecordingPhase.Finishing, s.App.State.Recording );
    }

    /// <summary>A save that failed keeps its take, and what it reports brings Recover and Discard back.</summary>
    [Fact]
    public void AFailedSaveCanBeRecoveredAgain( )
    {
        var s = Scenario.StartCanvas( );
        s.App.RecordingFound( );
        s.Command( CommandNames.RecoverRecording );

        s.App.RecordingFound( );
        s.Complete( Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) ), OperationCompletion<OperationMessage>.Failed( "No room" ) );

        Assert.Equal( "No room", s.App.State.Notices.Text );
        Assert.True( s.App.Availability( CommandNames.RecoverRecording ).Available );
    }

    /// <summary>With capture off a new recording is refused, while one under way can still be ended.</summary>
    [Fact]
    public void CaptureOffRefusesANewRecordingOnly( )
    {
        var off = new AppConfig { Capture = new( ) { Enabled = false } };
        var s = Scenario.StartCanvas( off ).Command( CommandNames.RecordScreen );

        Assert.Null( Label( s, Warning ) );
        Assert.False( s.App.Availability( CommandNames.RecordScreen ).Available );

        var running = Recording( );
        running.App.ApplyConfiguration( off );

        Assert.True( running.App.Availability( CommandNames.RecordScreen ).Available );
    }

    /// <summary>Every recorder reports its end, also one that was told to stop, and that report can arrive after the next recording has begun.</summary>
    [Fact]
    public void AnEarlierRecordersEndChangesNothing( )
    {
        var s = Recording( );
        var first = Start( s );
        s.Command( CommandNames.RecordScreen );
        s.Complete( Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) ), new OperationMessage( "Saved take.mp4" ) );
        s.Command( CommandNames.RecordScreen );
        Click( s, "Start" );
        s.Complete( s.Effects.OfType<StartScreenRecording>( ).Last( ), new RecordingBegun( ) );

        s.App.RecordingEnded( first );

        Assert.Equal( RecordingPhase.Recording, s.App.State.Recording );
        Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) );
    }

    /// <summary>The other chrome modes wait: passthrough sends clicks to the desktop, and the canvas would stop receiving Escape.</summary>
    [Theory]
    [InlineData( CommandNames.TogglePassthrough )]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.ToggleToolbar )]
    [InlineData( CommandNames.CycleToolbarDisplay )]
    [InlineData( CommandNames.FocusToolbar )]
    [InlineData( CommandNames.ToggleStatusBar )]
    public void TheOtherChromeModesWaitForTheRecording( string command )
    {
        var s = Recording( );

        Assert.Equal( "Stop the recording first", s.App.Availability( command ).Text );

        s.Command( command );

        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
    }

    /// <summary>A toast names files and offers buttons, so one showing goes and none comes while the video runs.</summary>
    [Fact]
    public void NoToastShowsDuringARecording( )
    {
        var s = Scenario.StartCanvas( );
        s.Press( 100, 200 ).Move( 300, 260 ).Release( );
        s.Command( CommandNames.SaveCanvasPng );
        s.Complete( s.Effects.OfType<ExportCanvas>( ).Last( ), new OperationMessage( "Saved one.png", false, "/tmp/one.png" ) );

        Assert.NotNull( Label( s, "Saved one.png" ) );

        s.Command( CommandNames.RecordScreen );
        Click( s, "Start" );

        Assert.Null( Label( s, "Saved one.png" ) );

        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );
        s.Command( CommandNames.SaveCanvasPng );
        s.Complete( s.Effects.OfType<ExportCanvas>( ).Last( ), new OperationMessage( "Saved two.png", false, "/tmp/two.png" ) );

        Assert.Null( Label( s, "Saved two.png" ) );
    }

    /// <summary>Every way into passthrough stays shut while recording, also the ones that draw through it.</summary>
    [Theory]
    [InlineData( CommandNames.PassthroughDrawToggle )]
    [InlineData( CommandNames.PassthroughDrawStroke )]
    public void DrawingThroughPassthroughWaitsForTheRecording( string command )
    {
        var s = Recording( ).Command( command );

        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );

        s.App.HoldDrawing( );

        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );
    }

    /// <summary>Capture can be turned off while the offer is open, and the setting then still holds.</summary>
    [Fact]
    public void StartHonoursCaptureTurnedOffMeanwhile( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );
        s.App.ApplyConfiguration( s.App.State.Config with { Capture = s.App.State.Config.Capture with { Enabled = false } } );

        Click( s, "Start" );

        Assert.Empty( s.Effects.OfType<StartScreenRecording>( ) );
        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
    }

    /// <summary>Recovering closes an open offer to start, whose Start could otherwise run beside the recovery and be ended by it.</summary>
    [Fact]
    public void RecoveringClosesTheOfferToStart( )
    {
        var s = Scenario.StartCanvas( );
        s.App.RecordingFound( );
        s.Command( CommandNames.RecordScreen ).Command( CommandNames.RecoverRecording );

        Assert.Null( Label( s, Warning ) );

        s.Key( "Enter" );

        Assert.Empty( s.Effects.OfType<StartScreenRecording>( ) );
    }

    /// <summary>A save that runs out of time sends nothing that counts, and must not leave the app hidden and refusing to record.</summary>
    [Fact]
    public void ASaveOutOfTimePutsEverythingBack( )
    {
        var s = Recording( ).Command( CommandNames.RecordScreen );

        s.Advance( 20 * 60_000 );

        Assert.Equal( RecordingPhase.Idle, s.App.State.Recording );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
    }

    private static OperationId Start( Scenario s ) => s.Effects.OfType<StartScreenRecording>( ).Last( ).Operation;

    private static Scenario Recording( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen );
        Click( s, "Start" );
        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );

        return s;
    }

    private static Domain.Rect2? Label( Scenario s, string text ) => s
        .App.Build( )
        .Where( node => node.Payload is WidgetVisual visual && visual.Label == text )
        .Select( node => ( Domain.Rect2? ) node.Bounds )
        .LastOrDefault( );

    private static void Click( Scenario s, string text )
    {
        var bounds = Label( s, text );
        Assert.NotNull( bounds );
        var center = bounds.Value.Center;
        s.Press( center.X, center.Y ).Release( );
    }
}
