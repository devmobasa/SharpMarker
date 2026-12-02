using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RegionSourceTests
{
    [AvaloniaFact]
    public async Task BorrowedPngFreezeIsCroppedWithoutRecapturing( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        var clipboard = new ExportTestClipboard( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        var outcome = session.Controller.Execute( CommandNames.ToggleFreeze );
        var request = Assert.Single( outcome.Effects.OfType<CaptureBackground>( ) );
        var asset = new AssetId( new string( 'a', AssetIdCharacters ) );
        using var completion = OperationCompletion.Of( new FrozenCaptured( request.Scene, new( asset, true ), TestImages.Png( ) ) );
        session.Handle( new Completed( session.Now, request.Operation, completion ) );
        session.Execute( CommandNames.CaptureClipboardRegion );
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        using var png = SKBitmap.Decode( clipboard.Bytes );
        Assert.Equal( 4, png.Width );
        Assert.Equal( 3, png.Height );
        Assert.Equal( 0, backend.Captures );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.Empty( session.ImageAssets );
    }

    [AvaloniaFact]
    public async Task MissingFrozenSourceNeverFallsBackToALiveScreenshot( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        var clipboard = new ExportTestClipboard( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        var admission = session.Controller.State.Operations.Admit( OperationSlot.Capture, UiText.English.Operations );
        session.Apply( Outcome.With( new CaptureScreen( admission.Id, "region", "clipboard" )
        {
            Frozen = new( new string( 'b', AssetIdCharacters ) ),
            Region = new( 0, 0, 200, 100 )
        } ) );
        await session.CaptureWork;

        Assert.Null( clipboard.Bytes );
        Assert.Equal( 0, backend.Captures );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task EscapeClosesPickerOrReviewWithoutAHistoryEdit( bool review )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );
        session.Resize( new( 400, 300 ), 2 );
        var before = session.Snapshot;
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        if ( review )
        {
            PreviewTestSteps.ChooseRegion( session );
            await session.CaptureWork;
        }

        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );

        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value is "region-picker" or "review" );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    private const int AssetIdCharacters = 64;
}
