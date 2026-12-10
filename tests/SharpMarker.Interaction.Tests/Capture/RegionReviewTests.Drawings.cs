using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RegionReviewTests
{
    [Fact]
    public void ConfiguredDrawingsCanBeTurnedOffForOneCaptureAndResetRestoresTheWholeCrop( )
    {
        var s = Review( drawings: true )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.D )
            .Key( TestKeys.R )
            .Key( TestKeys.Enter );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Equal( new byte[] { 1 }, delivery.Png.ToArray( ) );
        Assert.False( delivery.ScreenshotDrawings );
        Assert.Equal( new PixelCrop( 0, 0, 800, 600 ), delivery.Crop );
    }

    [Fact]
    public void EscapeCancelsPreparationAndLatePreparedPixelsCannotOpenReview( )
    {
        var s = Pick( );
        var request = Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.Effects.OfType<CancelOperation>( ), effect => effect.Operation == request.Operation );
        s.Complete( request, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 800, 600, new DiagnosticWorkerNotice( "Late" ) ) );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
    }

    [Fact]
    public void FailedDeliveryKeepsReviewForRetryAndSuccessClosesItWithoutExiting( )
    {
        var s = Review( )
            .Key( TestKeys.Enter );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        s.Complete( delivery, delivery.Fail( "Clipboard failed; file retained" ) );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Clipboard failed; file retained" } );
        s.Key( TestKeys.CtrlS );
        var retry = s
            .Effects.OfType<DeliverReview>( )
            .Last( );

        s.Complete( retry, new OperationMessage( "Saved crop" ) );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }

    [Fact]
    public void ReviewEscapeDoesNotWriteOrInsertAnything( )
    {
        var s = Review( )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
    }

    [Theory]
    [InlineData( "copy", "clipboard", true )]
    [InlineData( "save", "file", false )]
    [InlineData( "both", "both", false )]
    public void ClickingAnActionUsesTheSameTrimAndDrawingsAsItsAccelerator( string action, string sink, bool clipboard )
    {
        var s = Review( )
            .Key( TestKeys.CtrlAltDown );

        var toggle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:include drawings" ).Bounds.Center;

        s
            .Press( toggle.X, toggle.Y )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:include drawings" && node.Payload is WidgetVisual { Checked: true } );
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:" + action ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Equal( (sink, clipboard, new PixelCrop( 0, 1, 800, 600 )), (delivery.Sink, delivery.Clipboard, delivery.Crop) );
        Assert.Equal( new byte[] { 3 }, delivery.Png.ToArray( ) );
    }

    [Fact]
    public void ATrimGripCannotCrossTheOppositeEdgeAndThePreviewFollowsItsOnePixelCrop( )
    {
        var s = Review( );
        var fit = Assert.IsType<ReviewVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "review:image" )
                .Payload ).ImageBounds;

        s
            .Press( fit.Left, fit.Center.Y )
            .Move( fit.Right + 100, fit.Center.Y )
            .Release( )
            .Key( TestKeys.CtrlS );

        Assert.Equal( new PixelCrop( 799, 0, 800, 600 ), Assert.Single( s.Effects.OfType<DeliverReview>( ) )
            .Crop );

        var visual = Assert.IsType<ReviewVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "review:image" )
            .Payload );

        Assert.True( visual.DimTrim );
        Assert.InRange( visual.CropBounds.Width, .1f, 1 );
    }

    [Fact]
    public void HeldToggleAndTerminalKeysDoNotRepeatAndDeliveryLocksTheCrop( )
    {
        var s = Review( )
            .Key( TestKeys.D )
            .Key( TestKeys.D, repeat: true )
            .Key( TestKeys.B, repeat: true )
            .Key( TestKeys.Enter, repeat: true );

        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
        Assert.Empty( s.Effects.OfType<DeliverReview>( ) );
        s
            .Key( TestKeys.CtrlC )
            .Key( TestKeys.CtrlAltDown )
            .Key( TestKeys.D )
            .Key( TestKeys.B );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Equal( new byte[] { 3 }, delivery.Png.ToArray( ) );
        Assert.Equal( new PixelCrop( 0, 0, 800, 600 ), delivery.Crop );
        Assert.Empty( s.Effects.OfType<InsertReviewedRegion>( ) );
    }

    [Theory]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public void ReviewRefusesMissingNativeCaptureOnDesktopAndBoardsInsteadOfSkippingReview( bool reviewDefault, bool board )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = reviewDefault } } );
        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        s.Command( CommandNames.CaptureRegionInteractive );
        Assert.Equal( "Region review needs direct capture of this output", s.App.State.Notices.Text );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( CommandNames.CaptureSelection, "Ctrl+Shift+I", "default", false )]
    [InlineData( CommandNames.CaptureFileSelection, "Ctrl+Shift+S", "file", false )]
    [InlineData( CommandNames.CaptureClipboardSelection, null, "clipboard", false )]
    [InlineData( CommandNames.CaptureFileRegion, "Ctrl+Alt+6", "file", false )]
    [InlineData( CommandNames.CaptureClipboardRegion, "Ctrl+6", "clipboard", false )]
    [InlineData( CommandNames.CaptureFileSelection, "Ctrl+Shift+S", "file", true )]
    public void RegionShortcutDefaultsKeepPortalDeliveryWhenNativeCaptureIsUnavailable( string command, string? key, string sink, bool board )
    {
        var s = Scenario.Start( );
        if ( board )
        {
            s.Command( CommandNames.ToggleWhiteboard );
        }

        s.PressDefaultKeyOrRun( command, key );
        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( ("region", sink, true, ( Rect2? ) null), (capture.Area, capture.Sink, capture.Choosing, capture.Region) );
        Assert.Contains( "capture", s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Effects.OfType<PrepareRegionReview>( ) );
    }

    [Theory]
    [InlineData( CommandNames.CaptureSelection, false )]
    [InlineData( CommandNames.CaptureRegionInteractive, true )]
    public void BoardRegionsUseScreenCoordinatesAndReleaseTheirOwnFreezeEvenWhileZoomed( string command, bool review )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn )
            .Command( command );

        Assert.Empty( s.Effects.OfType<ListWindows>( ) );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Frozen, true ), new byte[] { 1 } ) );
        s
            .Press( 100, 120 )
            .Move( 500, 420 );

        var visual = Assert.IsType<ScreenRegionVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.RegionPicker )
            .Payload );

        Assert.Equal( "400 × 300", visual.Size );
        s.Release( );
        var region = review
            ? Assert.Single( s.Effects.OfType<PrepareRegionReview>( ) )
                .Region
            : Assert.Single( s.Effects.OfType<CaptureScreen>( ) ).Region;

        Assert.Equal( new Rect2( 100, 120, 500, 420 ), region );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
    }
}
