using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Copy text from screen and a capture copied to the clipboard flash the region they took while the overlay shows it: a picked region, a
/// review's crop, or the whole output. One that closes the overlay, saves only, fails, or whose region Wayscriber does not know shows nothing.
/// </summary>
public sealed partial class CopyFlashTests
{
    private static readonly AssetId Frozen = new( new string( 'c', 64 ) );

    private static readonly Rect2 Picked = new( 100, 120, 500, 420 );

    [Theory]
    [InlineData( true, true, false, true )]
    [InlineData( true, false, false, false )]
    [InlineData( true, true, true, false )]
    [InlineData( false, false, false, false )]
    public void ARegionScreenshotFlashesItsRegionOnlyWhenItWasCopiedAndTheOverlayStays( bool requested, bool copied, bool exit, bool flashes )
    {
        var s = Picker( CommandNames.CaptureSelection, new( ) { RegionReview = false } );
        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Complete( capture, Delivered( requested, copied, exit ) );

        Assert.Equal( flashes, Flash( s ) is not null );
        if ( flashes )
        {
            AssertOutline( Picked.Inflate( Gap ), Flash( s )!.Outline );
        }
    }

    [Fact]
    public void AReviewedCopyFlashesTheCropWhereItWasOnScreen( )
    {
        var s = Review( );
        s
            .Key( "Ctrl+Shift+ArrowLeft" )
            .Key( "Ctrl+Shift+ArrowUp" )
            .Key( TestKeys.CtrlC );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Null( Flash( s ) );
        s.Complete( delivery, new OperationMessage( new CopiedRegionNotice( 790, 590 ) ) );

        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        AssertOutline( new Rect2( 100, 120, 495, 415 ).Inflate( Gap ), Flash( s )!.Outline );
    }

    [Fact]
    public void AReviewedSaveDoesNotFlash( )
    {
        var s = Review( )
            .Key( TestKeys.CtrlS );

        s.Complete( Assert.Single( s.Effects.OfType<DeliverReview>( ) ), Delivered( false, false ) );

        Assert.Null( Flash( s ) );
    }

    [Fact]
    public void AFullScreenshotCopiedFlashesTheOutputsEdgeInsideIt( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.CaptureFullScreen );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, capture.Operation ) );
        s.Complete( capture, Delivered( true, true ) );

        var reach = CopyFlashValues.Reach;
        AssertOutline( new Rect2( reach, reach, 800 - reach, 600 - reach ), Flash( s )!.Outline );
    }

    [Fact]
    public void AWindowScreenshotHasNoKnownRegionAndDoesNotFlash( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.CaptureActiveWindow );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, capture.Operation ) );
        s.Complete( capture, Delivered( true, true ) );

        Assert.Null( Flash( s ) );
    }

    [Fact]
    public void CopyTextFromScreenFlashesTheRegionAsItsResultShows( )
    {
        var s = Reading( );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );

        // The sweep finishes its pass first; the outline flashes as the result chip appears.
        Assert.Null( Flash( s ) );
        s.Advance( 1199 );
        Assert.Null( Flash( s ) );

        s.Advance( 1 );
        var flash = Flash( s )!;
        Assert.Equal( 1, flash.Opacity );
        AssertOutline( new Rect2( 100, 100, 300, 140 ).Inflate( Gap ), flash.Outline );
        Assert.Contains( s.App.Build( ), node => node.Payload is ChipVisual );

        s.Advance( 350 );
        Assert.Null( Flash( s ) );
    }

    [Fact]
    public void ReadingNoTextOrFailingDoesNotFlash( )
    {
        var empty = Reading( );
        empty.Complete( Assert.Single( empty.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 0, false ) );
        empty.Advance( 1200 );

        Assert.Null( Flash( empty ) );

        var failed = Reading( );
        failed.Complete( Assert.Single( failed.Effects.OfType<RecognizeText>( ) ),
            OperationCompletion<TextRecognized>.Failed( "Install Tesseract to copy text from the screen" ) );

        failed.Advance( 1200 );

        Assert.Null( Flash( failed ) );
    }

    /// <summary>A screenshot saved, with the clipboard asked for and reached or not, closing the overlay or not.</summary>
    private static OperationMessage Delivered( bool requested, bool copied, bool exit = false ) =>
        new( new CaptureDeliveredNotice( new CaptureSavedNotice( "shot.png" ), requested, copied ), exit, "/tmp/shot.png" );

    /// <summary>A region picked from 100,120 to 500,420 over this output's verified freeze, for <paramref name="command"/>.</summary>
    private static Scenario Picker( string command, CaptureConfig? capture = null )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start( config with { Capture = capture ?? config.Capture } );
        s.App.DirectCapture = true;
        s.Command( command );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Frozen, true ), new byte[] { 1 } ) );

        return s
            .Press( Picked.Left, Picked.Top )
            .Move( Picked.Right, Picked.Bottom )
            .Release( );
    }

    /// <summary>The review card for the picked region, from an 800 × 600 image of it.</summary>
    private static Scenario Review( )
    {
        var s = Picker( CommandNames.CaptureRegionInteractive );
        var preparation = Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) );

        return s.Complete( preparation,
            new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 800, 600, new DiagnosticWorkerNotice( "Region" ) )
            {
                Region = new( null, s.Scene.Id, Picked, false )
            } );
    }

    /// <summary>Copy text from screen reading the region from 100,100 to 300,140.</summary>
    private static Scenario Reading( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Frozen, true ), new byte[] { 1 } ) );

        return s
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( );
    }
}
