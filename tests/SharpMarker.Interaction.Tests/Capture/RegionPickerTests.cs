using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Region screenshots and Capture region as image object pick their region in the overlay, over a verified frozen frame, and crop it from
/// that frame: what was shown is what is saved, and nothing hides or captures again.
/// </summary>
public sealed class RegionPickerTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    private static Scenario Picking( string command = CommandNames.CaptureSelection )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s.Command( command );

        return s;
    }

    private static Scenario Frozen( Scenario s, bool verified = true )
    {
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, verified ), new byte[] { 1 } ) );

        return s;
    }

    private static ScreenRegionVisual Visual( Scenario s ) => ( ScreenRegionVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.RegionPicker ).Payload;

    /// <summary>Answers the open picker's window listing, as the App does.</summary>
    private static Outcome Windows( Scenario s, IReadOnlyList<Rect2> windows ) =>
        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [.. windows.Select( window => new PickerWindow( window ) )] );

    [Fact]
    public void ARegionScreenshotFreezesVerifiedPixelsThenCropsTheDraggedRegionFromThem( )
    {
        var s = Picking( );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.True( Assert.Single( s.Effects.OfType<CaptureBackground>( ) )
            .RequireVerified );

        Assert.Single( s.Effects.OfType<ListWindows>( ) );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );

        Frozen( s )
            .Press( 100, 120 )
            .Move( 200, 160 )
            .Move( 300, 200 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( ("region", "default", new Rect2( 100, 120, 300, 200 ), Pixels), (capture.Area, capture.Sink, capture.Region, capture.Frozen) );
        Assert.False( capture.Choosing );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );

        // The picker's own freeze ends once the App has taken its pixels with the request.
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.True( s.Effects.IndexOf( capture ) < s.Effects.FindLastIndex( effect => effect is ClearFrozenAsset ) );
    }

    [Theory]
    [InlineData( CommandNames.CaptureFileSelection, "file" )]
    [InlineData( CommandNames.CaptureClipboardSelection, "clipboard" )]
    public void EachRegionCommandKeepsItsSink( string command, string sink )
    {
        var s = Frozen( Picking( command ) )
            .Key( TestKeys.CtrlA );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( (sink, new Rect2( 0, 0, 800, 600 )), (capture.Sink, capture.Region) );
    }

    /// <summary>
    /// Without a drag, the topmost window under the pointer is outlined and a click picks it; a click where no window is keeps the picker
    /// open. Windows arrive in scene coordinates and are shown, and picked, on screen.
    /// </summary>
    [Fact]
    public void AClickPicksTheTopmostWindowUnderThePointer( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s
            .Move( 200, 150 )
            .Command( CommandNames.CaptureSelection );

        Frozen( s );
        Windows( s, [new( 150, 100, 450, 300 ), new( 50, 50, 650, 500 )] );

        // Opening by keyboard outlines the window at the pointer already there, before any motion inside the picker.
        Assert.Equal( (new Rect2( 150, 100, 450, 300 ), true, "300 × 200"), (Visual( s )
            .Region, Visual( s )
            .Window, Visual( s )
            .Size) );

        s
            .Press( 700, 550 )
            .Release( );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        s
            .Press( 600, 450 )
            .Release( );

        Assert.Equal( new Rect2( 50, 50, 650, 500 ), Assert.Single( s.Effects.OfType<CaptureScreen>( ) )
            .Region );
    }

    [Fact]
    public void ADraggedRegionShowsItsSizeAndNotAWindow( )
    {
        var s = Frozen( Picking( ) );
        Windows( s, [new( 0, 0, 800, 600 )] );

        s
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.Equal( (new Rect2( 100, 100, 260, 190 ), false, "160 × 90"), (Visual( s )
            .Region, Visual( s )
            .Window, Visual( s )
            .Size) );
    }

    /// <summary>Zoomed in, the picker borrows the zoom's freeze, and a region or window on screen is the desktop's own region below it.</summary>
    [Fact]
    public void ZoomedInTheRegionIsTheDesktopsOwnAndTheZoomsFreezeStays( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s.Command( CommandNames.ZoomIn );
        Frozen( s );
        var zoom = s.App.State.Viewport.Zoom;
        s.Effects.Clear( );
        s.Command( CommandNames.CaptureSelection );
        Assert.Empty( s.Effects.OfType<CaptureBackground>( ) );
        Windows( s, [new( 100, 100, 200, 150 )] );
        var window = s.App.State.Viewport.ToScreen( new Rect2( 100, 100, 200, 150 ) );

        s
            .Press( window.Center.X, window.Center.Y )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.True( zoom > 1 );
        Assert.Equal( new Rect2( 100, 100, 200, 150 ), capture.Region );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
    }

    /// <summary>A screenshot is saved exactly, so a freeze the portal gave for zoom cannot serve it; Copy text from screen still reads it.</summary>
    [Fact]
    public void AnUnverifiedFreezeServesCopyTextButNotARegionScreenshot( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.Command( CommandNames.ZoomIn );
        Frozen( s, verified: false );

        s.Command( CommandNames.CaptureSelection );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Capturing a region needs an exact capture of this output", s.App.State.Notices.Text );

        s.Command( CommandNames.CopyTextFromScreen );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
    }

    /// <summary>A zoom's freeze already on its way serves the picker, but if the portal gave it, a screenshot cannot be cropped from it.</summary>
    [Fact]
    public void AnUnverifiedFreezeArrivingForThePickerIsRefusedWhenTheRegionIsChosen( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.CaptureSelection );

        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        Frozen( s, verified: false )
            .Key( TestKeys.CtrlA );

        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Capturing a region needs an exact capture of this output", s.App.State.Notices.Text );
    }

    /// <summary>Without direct capture a region screenshot is chosen in the portal, and an image object, which must be exact, is refused.</summary>
    [Fact]
    public void WithoutDirectCaptureTheScreenshotGoesToThePortalAndTheImageObjectIsRefused( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );

        s.Command( CommandNames.CaptureSelection );
        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( ("region", true, ( Rect2? ) null), (capture.Area, capture.Choosing, capture.Region) );
        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );

        var image = Scenario
            .Start( )
            .Command( CommandNames.CaptureRegionObject );

        Assert.Equal( "Capturing a region as an image needs direct capture of this output", image.App.State.Notices.Text );
        Assert.Empty( image.Effects.OfType<CaptureRegionObject>( ) );
    }

    /// <summary>Opting out of drawings keeps the existing portal route on a board; image-object capture still requires the live desktop.</summary>
    [Fact]
    public void OnABoardTheScreenshotGoesToThePortalAndTheImageObjectIsRefused( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false, IncludeDrawings = false } } );
        s.App.DirectCapture = true;
        s.Command( CommandNames.ToggleWhiteboard );

        s.Command( CommandNames.CaptureSelection );
        Assert.True( Assert.Single( s.Effects.OfType<CaptureScreen>( ) )
            .Choosing );

        var image = Scenario.Start( );
        image.App.DirectCapture = true;
        image
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.CaptureRegionObject );

        Assert.Equal( "Pick a region on the live desktop", image.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "escape" )]
    [InlineData( "right" )]
    public void EscapeOrARightClickCancelsAndThePickersFreezeEnds( string how )
    {
        var s = Frozen( Picking( ) );

        _ = how == "escape" ? s.Key( TestKeys.Escape ) : s.Press( 200, 200, button: MouseButton.Right );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
    }

    /// <summary>The picker's freeze failing ends the picker and says why, in the picker's words rather than an explicit freeze's.</summary>
    [Fact]
    public void AFailedFreezeEndsThePickerWithItsOwnNotice( )
    {
        var s = Picking( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), OperationCompletion<FrozenCaptured>.Failed( "No direct capture" ) );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Equal( "Capturing a region needs an exact capture of this output", s.App.State.Notices.Text );
    }

    [Fact]
    public void TheImageObjectPickerHasItsOwnLegendAndAsksForItsOwnRequest( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        Frozen( s.Command( CommandNames.CaptureRegionObject ) );

        Assert.Equal( "Drag a region or click a window to add it as an image · Esc cancels", Visual( s )
            .Legend );

        s
            .Press( 10, 20 )
            .Move( 50, 60 )
            .Move( 110, 70 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureRegionObject>( ) );
        Assert.Equal( (new Rect2( 10, 20, 110, 70 ), Pixels), (capture.Region, capture.Frozen) );
        Assert.Contains( "shape-clipboard", s.Surfaces );
        Assert.Empty( s.Effects.OfType<PrepareRegionReview>( ) );
    }

    /// <summary>
    /// Windows told after their picker closed are ignored, even when another picker has opened since: its own listing may already have
    /// arrived, and the earlier one must not replace it.
    /// </summary>
    [Fact]
    public void LateWindowsAreIgnoredEvenByAPickerOpenedSince( )
    {
        var s = Frozen( Picking( ) );
        var first = Assert.Single( s.Effects.OfType<ListWindows>( ) ).Picker;

        s.Key( TestKeys.Escape );
        Assert.Equal( Outcome.Ignored, s.App.ShowPickerWindows( first, [new( new( 0, 0, 10, 10 ) )] ) );

        s.Effects.Clear( );
        s.Command( CommandNames.CaptureSelection );
        Frozen( s );
        Assert.Equal( Outcome.Consumed, Windows( s, [new( 100, 100, 300, 300 )] ) );
        Assert.Equal( Outcome.Ignored, s.App.ShowPickerWindows( first, [new( new( 0, 0, 10, 10 ) )] ) );
        s.Move( 5, 5 );

        Assert.False( Visual( s )
            .Window );
    }

    /// <summary>
    /// A picked region's pixels are already in hand, so its request starts as a delivery: a chip that leaves the canvas usable, not a modal
    /// acquisition, while the screenshot is saved or copied.
    /// </summary>
    [Fact]
    public void APickedRegionIsDeliveredWithoutAModalAcquisition( )
    {
        var s = Frozen( Picking( "capture_clipboard_selection" ) )
            .Key( TestKeys.CtrlA );

        var delivery = Assert.Single( s.App.State.Surfaces.Items, surface => surface.Id.Value == "capture" );
        Assert.False( delivery.Traits.HasFlag( SurfaceTraits.Modal ) );
    }
}
