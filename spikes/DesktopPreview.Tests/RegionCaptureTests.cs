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
        Configure( session, files, review: false );
        var before = session.Snapshot;
        session.Execute( insert ? CommandNames.CaptureRegionObject : CommandNames.CaptureClipboardRegion );
        await session.CaptureWork;

        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Choose( session );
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
        Configure( session, files, review: true );
        var before = session.Snapshot;
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        Choose( session );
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

    internal static void Configure( PreviewSession session, ExportTestDirectory files, bool review )
    {
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { RegionReview = review, IncludeDrawings = false } }
        } );
    }

    internal static void Choose( PreviewSession session )
    {
        session.Handle( new PointerButton( session.Now, new( 100, 100 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 300, 250 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 300, 250 ), MouseButton.Left, false, Modifiers.None ) );
    }

    private static Task DrainReviewDelivery( PreviewSession session ) => session.CaptureWork;
}
