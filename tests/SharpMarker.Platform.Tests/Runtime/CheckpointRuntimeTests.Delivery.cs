using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.Platform.Tests;

public sealed partial class CheckpointRuntimeTests
{
    [Fact]
    public void AWithheldRestoreCallbackReportsTheTimeoutAndReleasesDeliveryExactlyOnce( )
    {
        using var fixture = new RuntimeFixture( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );

        fixture.Pump( );
        fixture.Server.SendFrameCallbacks = false;
        var restored = new List<bool>( );
        fixture.Runtime.CompleteCapture( new( 1 ), restored.Add );
        fixture.Pump( );
        Assert.Empty( restored );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 3 ) );
        fixture.Pump( );
        Assert.Equal( [false], restored );
        Assert.Contains( "acknowledgement timed out", fixture.Controller.State.Notices.Text );
        fixture.Server.SendFrameCallbacks = true;
        fixture.Pump( );
        Assert.Equal( [false], restored );
    }

    /// <summary>
    /// Closing the overlay calls back into the application, as a restore callback still awaited does. When that callback throws, the
    /// remaining steps still run and the connection still closes; once, the throw skipped them and left the surface mapped.
    /// </summary>
    [Fact]
    public void AClosingStepThatThrowsStillDisconnects( )
    {
        using var fixture = new RuntimeFixture( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );

        fixture.Pump( );
        fixture.Server.SendFrameCallbacks = false;
        fixture.Runtime.CompleteCapture( new( 1 ), _ => throw new InvalidOperationException( "restore failed" ) );
        fixture.Pump( );

        fixture.Runtime.Dispose( );

        Assert.True( fixture.Server.WaitForHangUp( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ) ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AcquisitionDeliveryWaitsForTheRestoredFrameWithoutReleasingKeyboardOwnership( bool callbacks )
    {
        using var fixture = new RuntimeFixture( callbacks: callbacks );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );

        fixture.Pump( );
        var restored = new List<bool>( );
        fixture.Runtime.CompleteCapture( new( 1 ), restored.Add );
        Assert.Empty( restored );
        fixture.Pump( );
        Assert.Equal( [false], restored );
        Assert.Equal( "opaque full", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
        Assert.DoesNotContain( "wl_surface.attach null", fixture.Server.Requests );
        fixture.Server.Chord( 59 ); // F1 still reaches the overlay after acquisition.
        fixture.Pump( );
        Assert.Contains( fixture.Controller.State.Surfaces.Items, surface => surface.Id.Value == TestSurfaceNames.Help );
    }

    /// <summary>
    /// Without frame callbacks nothing holds a render back, so a repaint that shows nothing new can come between the restore's commit and
    /// its callback. That repaint commits nothing and asks for no callback: the restore's still comes, and the acquisition waits for it
    /// rather than being told its restore was cancelled.
    /// </summary>
    [Fact]
    public void WithoutFrameCallbacksARepaintShowingNothingNewKeepsTheRestoreWaitingForItsFrame( )
    {
        using var fixture = new RuntimeFixture( callbacks: false );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );
        fixture.Pump( );
        fixture.Server.SendFrameCallbacks = false;
        var restored = new List<bool>( );
        fixture.Runtime.CompleteCapture( new( 1 ), restored.Add );
        fixture.Pump( );
        Assert.Empty( restored );

        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        Assert.Empty( restored );

        fixture.Server.SendFrameCallbacks = true;
        fixture.Server.Chord( 59 ); // F1 shows Help, whose commit has the compositor send the callbacks it held.
        fixture.Pump( );
        Assert.Equal( [false], restored );
    }

    /// <summary>
    /// A second acquisition can begin and complete before the first one's restoring commit, whose place its transparent frame takes. The
    /// first one's pixels are already acquired, so its acknowledgement is given once, as restored, instead of being dropped and leaving its
    /// worker waiting until its operation ends.
    /// </summary>
    [Fact]
    public void ARestoreTakenOverByALaterAcquisitionIsAcknowledgedOnceAsRestored( )
    {
        using var fixture = new RuntimeFixture( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );
        fixture.Pump( );

        var first = new List<bool>( );
        var second = new List<bool>( );
        fixture.Runtime.CompleteCapture( new( 1 ), first.Add );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 2 ), _ => { } ) );
        fixture.Runtime.CompleteCapture( new( 2 ), second.Add );
        fixture.Pump( );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 3 ) );
        fixture.Pump( );

        Assert.Equal( [false], first );
        Assert.Equal( [false], second );
    }

    /// <summary>
    /// A compositor that draws a software cursor puts it in its captures, so the eyedropper read the crosshair. The pointer hides
    /// before the transparent frame commits and gets its shape back with the restored frame, also where the overlay draws the shape itself.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ACaptureFrameHidesThePointerAndTheRestoredFrameGivesItsShapeBack( bool shapes )
    {
        using var fixture = new RuntimeFixture( cursorShapes: shapes );
        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );
        fixture.Runtime.SetCursor( "crosshair" );
        fixture.Pump( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );

        fixture.Pump( );
        var requests = fixture.Server.Requests.ToList( );
        var hidden = requests.IndexOf( "wl_pointer.set_cursor null" );
        Assert.InRange( hidden, 0, requests.FindLastIndex( request => request == "wl_surface.attach buffer" ) );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        requests = [.. fixture.Server.Requests];
        var crosshair = shapes ? " shape=8" : "cursor hotspot 11,11";
        var shape = requests.FindLastIndex( request => request.Contains( "set_shape", StringComparison.Ordinal ) ||
                                                       request.StartsWith( "cursor hotspot", StringComparison.Ordinal ) );

        Assert.True( shape > hidden );
        Assert.EndsWith( crosshair, requests[shape], StringComparison.Ordinal );
        Assert.Single( requests, "wl_pointer.set_cursor null" );
    }

    /// <summary>The eyedropper reads what the overlay shows; a capture frame shows nothing of the overlay, so it gives no pixel.</summary>
    [Fact]
    public void TheShownPixelIsTheLastFrameOnScreenAndNoneWhileACaptureFrameShows( )
    {
        using var fixture = new RuntimeFixture( board: new( 200, 40, 40 ) );
        var point = new Point2( 380, 120 );
        Assert.Equal( new Rgba( 200, 40, 40 ), fixture.Runtime.ShownPixel( point ) );
        Assert.Null( fixture.Runtime.ShownPixel( new( 400, 120 ) ) );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), _ => { } ) );

        fixture.Pump( );
        Assert.Null( fixture.Runtime.ShownPixel( point ) );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        Assert.Equal( new Rgba( 200, 40, 40 ), fixture.Runtime.ShownPixel( point ) );
    }

    /// <summary>
    /// Presentation feedback for the transparent commit starts the acquisition. From then on the overlay holds that frame: a change
    /// waits for the restore instead of committing a second transparent frame, and the owner loop sleeps instead of polling at once.
    /// </summary>
    [Fact]
    public void PresentedFeedbackStartsTheAcquisitionAndTheHeldOverlayCommitsNothingUntilRestore( )
    {
        using var fixture = new RuntimeFixture( presentation: FakePresentation.Presented );
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        Assert.Equal( [CaptureBarrier.Presented], starts );
        Assert.Single( fixture.Server.Requests, "wp_presentation.feedback" );
        var held = Commits( fixture );

        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.FromMilliseconds( 30 ) );

        Assert.Equal( held, Commits( fixture ) );
        Assert.True( fixture.Runtime.LastPollMilliseconds > 0, "A held capture frame must not make the owner loop poll without waiting." );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        Assert.Equal( held + 1, Commits( fixture ) );
        Assert.Equal( "opaque full", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
    }

    /// <summary>
    /// Without presented feedback, because the compositor has none, discarded it, or has not sent it within the wait, the frame callback
    /// starts the acquisition, which then keeps its own settle.
    /// </summary>
    [Theory]
    [InlineData( "none" )]
    [InlineData( "discarded" )]
    [InlineData( "withheld" )]
    public void WithoutPresentedFeedbackTheFrameCallbackStartsTheAcquisition( string feedback )
    {
        FakePresentation? presentation = feedback switch
        {
            "discarded" => FakePresentation.Discarded,
            "withheld" => FakePresentation.Withheld,
            _ => null
        };

        using var fixture = new RuntimeFixture( presentation: presentation );
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        if ( presentation == FakePresentation.Withheld )
        {
            Assert.Empty( starts );
            fixture.Clock.Advance( CaptureSuppression.FeedbackWait );
            fixture.Pump( );
        }

        Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        if ( presentation == FakePresentation.Withheld )
        {
            fixture.Server.ReleaseFeedback( true );
            fixture.Flush( );
            Assert.Equal( [CaptureBarrier.FrameCallback], starts );
        }
    }

    /// <summary>
    /// Presented feedback can start the acquisition before the transparent frame's callback arrives. The restore must not wait for that
    /// callback, or a compositor that sends it late, or never, would keep the overlay hidden.
    /// </summary>
    [Fact]
    public void TheRestoreDoesNotWaitForTheTransparentFramesCallback( )
    {
        using var fixture = new RuntimeFixture( presentation: FakePresentation.Presented );
        fixture.Server.SendFrameCallbacks = false;
        var starts = new List<CaptureBarrier>( );
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), starts.Add ) );
        fixture.Pump( );
        Assert.Equal( [CaptureBarrier.Presented], starts );
        var held = Commits( fixture );

        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );

        Assert.Equal( held + 1, Commits( fixture ) );
        Assert.Equal( "opaque full", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
    }

    private static int Commits( RuntimeFixture fixture ) => fixture.Server.Requests.Count( request => request == "wl_surface.commit" );

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void SuppressionCommitsNoOpaqueRegionBeforeAcquisitionAndOnlyItsOwnerRestores( bool callbacks )
    {
        using var fixture = new RuntimeFixture( callbacks: callbacks );
        var before = fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" );
        var starts = 0;
        Assert.True( fixture.Runtime.SuppressForCapture( new( 1 ), barrier =>
        {
            Assert.Equal( CaptureBarrier.FrameCallback, barrier );
            Assert.True( fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" ) > before );
            Assert.Equal( "opaque null", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
            starts++;
        } ) );

        Assert.Equal( 0, starts );
        fixture.Pump( );
        Assert.Equal( 1, starts );
        Assert.False( fixture.Runtime.IsSharp );
        fixture.Runtime.CancelCapture( new( 1 ) );
        fixture.Runtime.CompleteCapture( new( 99 ) );
        fixture.Pump( );
        Assert.Equal( "opaque null", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
        fixture.Runtime.CompleteCapture( new( 1 ) );
        fixture.Pump( );
        Assert.Equal( "opaque full", fixture.Server.Requests.Last( request => request.StartsWith( "opaque " ) ) );
        Assert.True( fixture.Runtime.IsSharp );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void CaptureAndExportWaitForASharpSubmittedFrame( bool export, bool callbacks )
    {
        using var fixture = new RuntimeFixture( callbacks: callbacks );
        fixture.Controller.Execute( CommandNames.ZoomIn );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        Assert.True( fixture.Controller.IsViewGestureActive );
        var before = fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" );
        Effect request = export
            ? new ExportCanvas( new( 1 ), fixture.Controller.State.Session, fixture.Controller.State.Scene.Id, true, false )
            : new CaptureScreen( new( 1 ), "full", "clipboard" );

        fixture.OnEffect = effect =>
        {
            if ( effect == request )
            {
                fixture.Controller.Tell( "Sharp effect delivered" );
            }
        };

        fixture.Controller.State.Surfaces.Push( new CaptureRequestSurface( request ) );
        fixture.Server.Key( 30, true );
        fixture.Pump( );
        var delivery = Assert.Single( fixture.Delivered, delivery => delivery.Effect == request );
        Assert.False( delivery.Transient );
        Assert.True( delivery.Commits > before );
        Assert.True( fixture.Server.Requests.Count( request => request == "wl_surface.attach buffer" ) > delivery.Commits );
    }

    [Theory]
    [InlineData( "tick" )]
    [InlineData( "paint" )]
    [InlineData( "repeat" )]
    public void TickPaintAndRepeatIOExceptionUseTheSameFailureBudget( string path )
    {
        using var fixture = new RuntimeFixture( );
        var failing = new FailingSurface( path );
        fixture.Controller.State.Surfaces.Push( failing );
        if ( path == "repeat" )
        {
            fixture.Server.RepeatInfo( 25, 100 );
            fixture.Server.Key( 106, true );
            fixture.Pump( );
            fixture.Clock.Advance( TimeSpan.FromSeconds( 1 ) );
        }

        fixture.Runtime.RequestFrame( );
        fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.Zero );

        Assert.True( failing.Failures > 0 );
        Assert.False( fixture.Runtime.ExitRequested );
    }

    [Fact]
    public void HeldBackspaceDeletesFromThePaletteQueryAtTheCompositorRepeatRate( )
    {
        using var fixture = new RuntimeFixture( );

        string? Query( ) => fixture.Controller.Router.TextInput?.Text;

        fixture.Controller.Execute( CommandNames.OpenCommandPalette );
        fixture.Controller.Handle( new TextCommit( 0, "abcdef", 0, 0 ) );
        fixture.Server.RepeatInfo( 25, 100 ); // 100 ms delay, then one repeat every 40 ms.
        fixture.Server.Key( 14, true );
        fixture.Pump( );
        Assert.Equal( "abcde", Query( ) );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 99 ) );
        fixture.Pump( );
        Assert.Equal( "abcde", Query( ) );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        fixture.Pump( );
        Assert.Equal( "abcd", Query( ) );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 39 ) );
        fixture.Pump( );
        Assert.Equal( "abcd", Query( ) );

        fixture.Clock.Advance( TimeSpan.FromMilliseconds( 1 ) );
        fixture.Pump( );
        Assert.Equal( "abc", Query( ) );

        fixture.Server.Key( 14, false );
        fixture.Pump( );
        fixture.Clock.Advance( TimeSpan.FromSeconds( 1 ) );
        fixture.Pump( );
        Assert.Equal( "abc", Query( ) );
    }

    [Fact]
    public void ExceptionAfterPrepareReadCancelsTheReadSoTheNextStepWorks( )
    {
        using var fixture = new RuntimeFixture( notice: "deadline" );
        fixture.Clock.OnStamp = static ( ) =>
        {
            throw new InvalidOperationException( "poll setup proof" );
        };

        Assert.Throws<InvalidOperationException>( ( ) => fixture.Runtime.Step( fixture.Queue, _ => { }, TimeSpan.Zero ) );

        fixture.Clock.OnStamp = null;
        fixture.Pump( );
        Assert.False( fixture.Runtime.ExitRequested );
    }

    [Fact]
    public void InitializationKeepsVisibleConfigurationNotice( )
    {
        using var fixture = new RuntimeFixture( notice: "Configuration has invalid values." );
        Assert.Contains( fixture.Controller.Build( ), node => node.Payload is StatusVisual { Notice: "Configuration has invalid values." } );
    }

    [Fact]
    public void RealDispatcherAppliesImeTextOnceAndSharesTextGeometry( )
    {
        using var fixture = new RuntimeFixture( textInput: true );
        fixture.Controller.Execute( CommandNames.EnterTextMode );
        fixture.Controller.Handle( new PointerButton( 0, new( 100, 150 ), MouseButton.Left, true, Modifiers.None ) );
        fixture.Controller.Handle( new PointerButton( 0, new( 100, 150 ), MouseButton.Left, false, Modifiers.None ) );
        fixture.Runtime.RequestFrame( );
        fixture.Pump( );
        fixture.Server.TextEnter( );
        fixture.Pump( );
        fixture.Server.CommitText( "Ω界" );
        fixture.Server.TextDone( 0 ); // Deliberately stale: text must still reach the real controller.
        fixture.Pump( );
        Assert.Equal( "Ω界", fixture.Controller.Router.TextInput?.Text );
        Assert.DoesNotContain( "Ω界Ω界", fixture.Server.SurroundingTexts );
        fixture.Server.TextDone( 1 );
        fixture.Pump( );
        Assert.Contains( "Ω界", fixture.Server.SurroundingTexts );
        var caret = ( TextCaretVisual ) fixture
            .Controller.Build( )
            .Single( node => node.Payload is TextCaretVisual ).Payload;

        var expected = fixture.Text.Layout( "Ω界", fixture.Controller.State.Session.Tools.Text, null );
        Assert.Equal( expected
            .Lines[^1]
            .Carets[^1].X, caret.Position.X, 2 );
    }

    /// <summary>An output that changes size closes the ruler, and the cursor it set goes back to the default with it.</summary>
    [Fact]
    public void AResizeThatClosesTheRulerGivesTheCursorBack( )
    {
        using var fixture = new RuntimeFixture( cursorShapes: true );
        fixture.Server.EnterPointer( 40, 40 );
        fixture.Pump( );
        fixture.Controller.Execute( CommandNames.ToggleMeasure );
        fixture.Runtime.SetCursor( "crosshair" );
        fixture.Pump( );

        fixture.Server.ConfigureLayer( 520, 300 );
        fixture.Pump( );

        var shape = fixture.Server.Requests.Last( request => request.Contains( "set_shape", StringComparison.Ordinal ) );
        Assert.EndsWith( " shape=1", shape, StringComparison.Ordinal );
        Assert.False( fixture.Controller.State.Surfaces.Contains( new( "measure" ) ) );
    }
}
