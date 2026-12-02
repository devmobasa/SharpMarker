using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RegionReviewTests
{
    [AvaloniaTheory]
    [InlineData( CommandNames.CaptureClipboardRegion )]
    [InlineData( CommandNames.CaptureClipboardSelection )]
    [InlineData( CommandNames.CaptureFileSelection )]
    public async Task PermissionRetryReturnsToRegionPickingAfterAuthorization( string command )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        session.Execute( command );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );
        Assert.Equal( 0, backend.Requests );
        session.Handle( new Tick( session.Now ) );
        session.RetryScreenCapture( );
        await session.CaptureWork;
        Assert.Contains( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "region-picker" );
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;

        var bytes = clipboard.Bytes;
        if ( command == CommandNames.CaptureFileSelection )
        {
            bytes = File.ReadAllBytes( Assert.Single( Directory.GetFiles( files.Path ) ) );
        }

        Assert.NotNull( bytes );
        using var png = SKBitmap.Decode( bytes );
        Assert.Equal( 4, png.Width );
        Assert.Equal( 3, png.Height );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task ReviewCutUndoRedoAndInsertionUseTheSameFrozenPixels( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Result = ReviewDesktop( ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.CaptureTargetRequested = ( ) => new( 7, 800, 600, Environment.ProcessId );
        session.Resize( new( 800, 600 ), 1 );
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        var before = session.Snapshot;
        var original = Visual( session );
        Key( session, KeyCode.X );
        var fit = original.ImageBounds;
        var start = new Point2( fit.Left + fit.Width / 4, fit.Top + fit.Height / 2 );
        var end = new Point2( fit.Left + fit.Width / 2, fit.Top + fit.Height / 2 );
        session.Handle( new PointerButton( session.Now, start, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, end, PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, end, MouseButton.Left, false, Modifiers.None ) );
        await session.CaptureWork;
        var cut = Visual( session );
        Assert.True( cut.CropLocked );
        Assert.True( cut.ImageBounds.Width < original.ImageBounds.Width );
        Key( session, KeyCode.Z, Modifiers.Ctrl );
        Assert.Equal( original.ImageBounds, Visual( session ).ImageBounds );
        Key( session, KeyCode.Y, Modifiers.Ctrl );
        await session.CaptureWork;
        Assert.Equal( cut.ImageBounds, Visual( session ).ImageBounds );
        Assert.Same( before, session.Snapshot );
        Key( session, KeyCode.B );
        await session.CaptureWork;

        var inserted = Assert.IsType<ImageShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( new Point2( 100, 100 ), inserted.Placement.Origin );
        Assert.Single( session.ImageAssets );
        Assert.Equal( 1, backend.Captures );
        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "review" );
    }

    [AvaloniaFact]
    public async Task RegionReviewTogglesRawAndDrawingsAndDeliveryPreservesHistory( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        var clipboard = new ExportTestClipboard( );
        using var session = ScreenCaptureTests.Session( backend, files, clipboard );
        session.Resize( new( 400, 300 ), 2 );
        session.Execute( CommandNames.SetDrawingColor, new Rgba( 0, 255, 0, 255 ) );
        session.AddTestScene( );
        Assert.Equal( 0, backend.Captures );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: true );
        var before = session.Snapshot;
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        Assert.Equal( 1, backend.Captures );
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        Assert.Equal( 1, backend.Captures );
        var raw = Visual( session ).Preview
            .ToArray( );
        Key( session, KeyCode.D );
        var drawings = Visual( session ).Preview
            .ToArray( );
        Assert.NotEqual( raw, drawings );
        Key( session, KeyCode.D );
        var restored = Visual( session ).Preview
            .ToArray( );
        Assert.Equal( raw, restored );
        Key( session, KeyCode.D );
        Key( session, KeyCode.C, Modifiers.Ctrl );
        await session.CaptureWork;
        Assert.NotNull( clipboard.Bytes );

        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "review" );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaFact]
    public async Task DirectFrozenRegionHonorsJpegButReviewSavesPngWithoutExit( )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );
        session.Resize( new( 400, 300 ), 2 );
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { Format = "jpeg", IncludeDrawings = false, RegionReview = false } }
        } );
        session.Execute( CommandNames.CaptureFileRegion );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        var jpeg = Assert.Single( Directory.GetFiles( files.Path ) );
        Assert.EndsWith( ".jpg", jpeg, StringComparison.Ordinal );
        session.Execute( CommandNames.CaptureRegionInteractive );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.CaptureWork;
        var hides = 0;
        session.HideRequested += ( ) => hides++;
        Key( session, KeyCode.S, Modifiers.Ctrl );
        await session.CaptureWork;

        Assert.Contains( Directory.GetFiles( files.Path ), path => path.EndsWith( ".png", StringComparison.Ordinal ) );
        Assert.Equal( 0, hides );
    }

    private static ReviewVisual Visual( PreviewSession session )
    {
        var visuals = session.Controller
            .Build( )
            .Select( node => node.Payload )
            .OfType<ReviewVisual>( );

        return Assert.Single( visuals );
    }

    private static SharpMarker.Platform.Mac.MacCaptureResult ReviewDesktop( )
    {
        using var bitmap = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Opaque );
        bitmap.Erase( SKColors.Red );
        var bytes = bitmap
            .GetPixelSpan( )
            .ToArray( )
            .ToImmutableArray( );

        return new( new( 7, 800, 600, bytes ) );
    }

    private static void Key( PreviewSession session, KeyCode key, Modifiers mods = Modifiers.None ) =>
        session.Handle( new KeyEvent( session.Now, key, "", true, false, mods ) );
}
