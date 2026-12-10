using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RegionCaptureTests
{
    [Fact]
    public void RegionEffectsHaveHostHandlers( )
    {
        Type[] effects = [typeof( ListWindows ), typeof( CaptureRegionObject ), typeof( PrepareRegionReview ),
            typeof( InsertReviewedRegion ), typeof( PrepareReviewCuts )];
        Assert.All( effects, type => Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[type].Handler ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PickerUsesOneFrozenFrameAndReleasesItAfterDeliveryOrInsertion( bool insert )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        var clipboard = new ExportTestClipboard( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        var before = session.Snapshot;
        session.Execute( insert ? CommandNames.CaptureRegionObject : CommandNames.CaptureClipboardRegion );
        await session.CaptureWork;

        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        await session.ImageWork;
        Assert.Equal( 1, backend.Captures );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        if ( insert )
        {
            var image = Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
            Assert.Equal( new Point2( 100, 100 ), image.Placement.Origin );
            Assert.Equal( new Size2( 200, 150 ), image.Size );
            Assert.Single( session.ImageAssets );
            session.Execute( CommandNames.Undo );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            session.Execute( CommandNames.Redo );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
        }
        else
        {
            using var png = SKBitmap.Decode( clipboard.Bytes );
            Assert.NotNull( png );
            Assert.Equal( 4, png.Width );
            Assert.Equal( 3, png.Height );
            Assert.Equal( SKColors.Red, png.GetPixel( 0, 0 ) );
            Assert.Same( before.Document, session.Snapshot.Document );
            Assert.Same( before.Histories, session.Snapshot.Histories );
        }
    }

    [AvaloniaFact]
    public async Task RegionReviewCopiesFrozenCropWithoutRecapturingOrEditingHistory( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: true );
        var before = session.Snapshot;
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        session.Handle( new KeyEvent( session.Now, KeyCode.C, "c", true, false, Modifiers.Ctrl ) );
        await DrainReviewDelivery( session );

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 4, png.Width );
        Assert.Equal( 3, png.Height );
        Assert.Equal( 1, backend.Captures );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
    }

    [AvaloniaFact]
    public async Task FrozenRegionIncludesPracticeInkAndOmitsHiddenDrawingInk( )
    {
        const int width = 800;
        const int height = 600;
        using var files = new ExportTestDirectory( );
        using var desktop = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        desktop.Erase( SKColors.Red );
        var target = ScreenCaptureTests.PreviewTarget with { PixelWidth = width, PixelHeight = height };
        var backend = new FakeMacCaptureBackend { Result = new( new( target.DisplayId, width, height, [.. desktop.Bytes] ) ) };
        var clipboard = new ExportTestClipboard( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.CaptureTargetRequested = ( ) => target;
        session.Resize( new( width, height ), 1 );
        var capture = files.Config with { RegionReview = false, IncludeDrawings = true };
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = capture } } );

        DrawRectangle( session, new( 0, 255, 0, 255 ), 160 );
        var original = session.Snapshot.Document;
        Assert.Single( original.Active.Shapes.OfType<RectangleShape>( ) );

        session.Execute( CommandNames.ReplayTour );
        DrawRectangle( session, new( 0, 0, 255, 255 ), 190 );
        Assert.Single( session.Controller.State.Scene.Shapes.OfType<RectangleShape>( ) );

        session.Execute( CommandNames.CaptureClipboardRegion );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;

        Assert.Equal( 1, backend.Captures );
        Assert.Same( original, session.Snapshot.Document );
        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 200, png.Width );
        Assert.Equal( 150, png.Height );

        // Sample the top edges of the original rectangle and the practice rectangle.
        Assert.Equal( png.GetPixel( 100, 20 ), png.GetPixel( 100, 60 ) );
        Assert.Equal( SKColors.Blue, png.GetPixel( 100, 90 ) );
    }

    private static void DrawRectangle( PreviewSession session, Rgba color, float top )
    {
        session.Execute( CommandNames.EnterRectangleMode );
        session.Execute( CommandNames.SetDrawingColor, color );

        var start = new Point2( 160, top );
        var end = new Point2( 360, top + 140 );
        session.Handle( new PointerButton( session.Now, start, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, end, PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, end, MouseButton.Left, false, Modifiers.None ) );
    }

    [AvaloniaFact]
    public async Task FrozenAnnotatedExportNeedsNoNewCaptureAndIncludesDesktop( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        session.Execute( CommandNames.CopyAnnotatedScreenPng );
        await DrainReviewDelivery( session );

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( SKColors.Red, png.GetPixel( 0, 0 ) );
        Assert.Equal( 1, backend.Captures );
    }

    private static Task DrainReviewDelivery( PreviewSession session ) => session.CaptureWork;
}
