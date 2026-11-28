using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Copy text from screen, as wayscriber's: a region chosen over the frozen desktop is read by a worker, and only a count comes back.</summary>
public sealed class TextRecognitionTests
{
    private static readonly AssetId Pixels = new( new string( 'd', 64 ) );

    [Fact]
    public void CtrlShiftXFreezesTheScreenThenADragReadsItsRegionAndTheFreezeEnds( )
    {
        var s = Scenario.Start( );

        s
            .PressDefaultKey( CommandNames.CopyTextFromScreen, "Ctrl+Shift+X" )
            .Key( TestKeys.CtrlShiftX, pressed: false );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s
            .Press( 10, 10 )
            .Move( 100, 100 )
            .Release( );

        Assert.Empty( s.Effects.OfType<RecognizeText>( ) );

        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        s
            .Press( 100, 120 )
            .Move( 200, 160 )
            .Move( 300, 200 )
            .Release( );

        var read = Assert.Single( s.Effects.OfType<RecognizeText>( ) );
        Assert.Equal( new RecognizeText( read.Operation, Pixels, new( 100, 120, 300, 200 ), new( 800, 600 ), "eng" ), read );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Contains( "text-scan", s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ZoomedItReadsTheZoomsFreezeInItsOwnCoordinatesAndLeavesItShowing( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Effects.Clear( );
        var viewport = s.App.State.Viewport;

        s
            .Key( TestKeys.CtrlShiftX )
            .Press( 120, 120 )
            .Move( 240, 240 )
            .Release( );

        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        var read = Assert.Single( s.Effects.OfType<RecognizeText>( ) );
        Assert.Equal( Rect2.FromPoints( viewport.ToScene( new Point2( 120, 120 ) ), viewport.ToScene( new Point2( 240, 240 ) ) ), read.Region );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Equal( viewport.Zoom, s.App.State.Viewport.Zoom );
    }

    [Fact]
    public void ABlurKeepsTheFreezeItWasDrawnOn( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Effects.Clear( );

        s
            .Key( TestKeys.CtrlShiftX )
            .Key( TestKeys.CtrlA );

        Assert.Equal( new Rect2( 0, 0, 800, 600 ), Assert.Single( s.Effects.OfType<RecognizeText>( ) )
            .Region );

        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
    }

    [Theory]
    [InlineData( TestKeys.Escape )]
    [InlineData( TestKeys.CtrlA )]
    public void AfterGoLiveABlurDoesNotKeepTheFreezeTextRecognitionMade( string key )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Command( CommandNames.ReturnToTransparent );
        Assert.Null( s.App.State.Viewport.Frozen );
        s.Effects.Clear( );

        s.Key( TestKeys.CtrlShiftX );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'f', 64 ) ), true ), new byte[] { 1 } ) );

        s.Key( key );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
        var ended = s.Effects.FindLastIndex( effect => effect is ClearFrozenAsset );
        Assert.True( ended > s.Effects.FindLastIndex( effect => effect is RecognizeText ) );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "same" )]
    [InlineData( "other" )]
    public void ABlurWhoseFreezeArrivesAfterTheSelectorsKeepsItWhateverItsPixels( string pixels )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        var blur = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Effects.Clear( );
        s.Key( TestKeys.CtrlShiftX );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        var blurs = pixels == "same" ? Pixels : new( new string( 'f', 64 ) );

        s
            .Complete( blur, new FrozenCaptured( s.Scene.Id, new( blurs, true ), new byte[] { 1 } ) )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( blurs, s.App.State.Viewport.Frozen?.Asset );
    }

    /// <summary>
    /// A blur moved after Go live and deleted while its freeze is on its way publishes nothing, so the freeze it brings must not take
    /// the selector's place: canceling the selector still ends it, whatever its pixels.
    /// </summary>
    [Theory]
    [InlineData( "same" )]
    [InlineData( "other" )]
    public void ARejectedBlurDoesNotTakeOverTheSelectorsFreeze( string pixels )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s
            .Press( 400, 200 )
            .Move( 480, 260 )
            .Release( )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.EnterSelectMode );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        s.Effects.Clear( );
        s
            .Press( 140, 230 )
            .Release( )
            .Command( CommandNames.NudgeSelectionRight );

        var blur = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Command( CommandNames.DeleteSelected );
        s.Effects.Clear( );
        s.Key( TestKeys.CtrlShiftX );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        s.Complete( blur, new FrozenCaptured( s.Scene.Id, new( pixels == "same" ? Pixels : new( new string( 'f', 64 ) ), true ), new byte[] { 1 } ) );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.True( s.Effects.FindLastIndex( effect => effect is ClearFrozenAsset ) > s.Effects.FindLastIndex( effect => effect is InstallFrozenAsset ) );
    }

    [Theory]
    [InlineData( TestKeys.Escape )]
    [InlineData( TestKeys.CtrlShiftX )]
    [InlineData( "right" )]
    public void EscapeTheKeyAgainOrARightClickCancelsAndTheFreezeEnds( string how )
    {
        var s = Ready( );

        if ( how == "right" )
        {
            s.Press( 300, 300, button: MouseButton.Right );
        }
        else
        {
            s.Key( how );
        }

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<RecognizeText>( ) );
    }

    [Fact]
    public void CancelingBeforeTheFreezeArrivesCancelsIt( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlShiftX );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        s.Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == capture.Operation );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
    }

    [Fact]
    public void AClickOrATinyDragKeepsTheSelectorOpen( )
    {
        var s = Ready( );

        s
            .Press( 200, 200 )
            .Release( )
            .Press( 200, 200 )
            .Move( 203, 260 )
            .Release( );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Empty( s.Effects.OfType<RecognizeText>( ) );

        s
            .Press( 200, 200 )
            .Move( 204, 204 )
            .Release( );

        Assert.Equal( new Rect2( 200, 200, 204, 204 ), Assert.Single( s.Effects.OfType<RecognizeText>( ) )
            .Region );
    }

    [Fact]
    public void TheResultIsToldThenShownBesideTheRegionUntilItFades( )
    {
        var s = Ready( )
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( );

        var read = Assert.Single( s.Effects.OfType<RecognizeText>( ) );

        s.Complete( read, new TextRecognized( 12, false ) );

        Assert.Equal( "Copied 12 characters", s.App.State.Notices.Text );
        Assert.Contains( s.App.Build( ), node => node.Payload is TextScanVisual );
        s.Advance( 1300 );
        var chip = Assert.Single( s.App.Build( ), node => node.Payload is ChipVisual );
        Assert.Equal( "Copied 12 characters", (( ChipVisual ) chip.Payload).Label );
        Assert.True( chip.Bounds.Top >= 140 );

        s.Advance( 5000 );

        Assert.DoesNotContain( "text-scan", s.Surfaces );
    }

    [Fact]
    public void TheSweepAndTheFadeWakeTheOwnerLoopWithoutInput( )
    {
        // The owner loop sends a tick only once a deadline is due, so each frame must stay due until a tick takes it.
        // The copy flash that goes with the chip asks for frames of its own; CopyFlashTests follows those.
        var s = Ready( new AppConfig { Overlay = new( ) { CopyFlash = false } } )
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( )
            .Wait( 20 );

        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 12 ), s.App.NextDelay( ) );

        // The chip shows when the pass ends at 1200 ms and starts to fade at 5250 ms; its last frame at 5700 ms removes it.
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );
        s.Advance( 1300 );
        Assert.Equal( TimeSpan.FromMilliseconds( 5250 - 1320 ), s.App.NextDelay( ) );
        s.Wait( 3940 );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 4 ), s.App.NextDelay( ) );
        s.Advance( 430 );
        Assert.Contains( "text-scan", s.Surfaces );
        s.Wait( 10 );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );
        Assert.DoesNotContain( "text-scan", s.Surfaces );
    }

    [Theory]
    [InlineData( 0, false, "No text found" )]
    [InlineData( 1, false, "Copied 1 character" )]
    [InlineData( 30, true, "Copied 30 characters · some were unreadable" )]
    public void TheCountIsAllThatIsTold( int characters, bool unreadable, string notice )
    {
        var s = Ready( )
            .Key( TestKeys.CtrlA );

        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( characters, unreadable ) );

        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    [Fact]
    public void AFailureIsToldInItsOwnWords( )
    {
        var s = Ready( )
            .Key( TestKeys.CtrlA );

        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ),
            OperationCompletion<TextRecognized>.Failed( "Install Tesseract to copy text from the screen" ) );

        Assert.Equal( "Install Tesseract to copy text from the screen", s.App.State.Notices.Text );
    }

    [Fact]
    public void AFailedFreezeClosesTheSelector( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), OperationCompletion<FrozenCaptured>.Failed( "Screen capture failed" ) );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Screen capture failed", s.App.State.Notices.Text );
    }

    [Fact]
    public void AFreezeThatNeverArrivesGivesUpWithTheZoomsDeadline( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.CtrlShiftX );

        s.Advance( 5000 );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Screen capture for text recognition failed", s.App.State.Notices.Text );
    }

    [Fact]
    public void ASecondReadIsRefusedWhileTheFirstRuns( )
    {
        var s = Ready( )
            .Key( TestKeys.CtrlA );

        s.Key( TestKeys.CtrlShiftX );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Text recognition is already running", s.App.State.Notices.Text );
    }

    [Fact]
    public void OnABoardOrWithCaptureDisabledItIsRefused( )
    {
        var board = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard );

        var disabled = Scenario.Start( new AppConfig { Capture = new( ) { Enabled = false } } );

        Assert.Equal( RefusalReason.NotTransparent, board.App.Availability( CommandNames.CopyTextFromScreen )
            .Reason );

        Assert.Equal( RefusalReason.CaptureDisabled, disabled.App.Availability( CommandNames.CopyTextFromScreen )
            .Reason );

        board.Key( TestKeys.CtrlShiftX );
        disabled.Key( TestKeys.CtrlShiftX );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, board.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, disabled.Surfaces );
    }

    [Fact]
    public void HidingTheOverlayClosesTheSelectorAndItsFreeze( )
    {
        var s = Ready( );

        s.Effects.AddRange( s.App.Suspend( )
            .Effects );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    /// <summary>The selector is open over a freeze of its own.</summary>
    private static Scenario Ready( AppConfig? config = null )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( config ) )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Effects.Clear( );

        return s;
    }
}
