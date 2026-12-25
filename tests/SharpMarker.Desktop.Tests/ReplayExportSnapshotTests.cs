using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class ReplayExportSnapshotTests
{
    [AvaloniaFact]
    public async Task RetainedImageSurvivesSourceRemovalWhileExportIsWaiting( )
    {
        await ReplayExportTests.RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );

        using var source = new PreviewSession( );
        ImageFeatureTests.ImportScene( source );
        source.AddTestScene( );

        using var store = new SessionStore( directory.File( "Source.wayscriber" ) );
        using var saved = store.Save( source.Snapshot, 0, source.ImageAssets ).Value;
        Assert.NotNull( saved );

        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new ReplayExportTests.ReplayClipboard { Pending = pending };

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        session.Restore( saved.Session );
        session.RetainAssetsRequested = snapshot => saved.Retain( ) with { Session = snapshot };
        ReplayExportTests.Configure( session, directory.Root );

        ReplayExportTests.Save( session, CommandNames.ExportReplayGif, copy: true );
        Assert.Equal( 1, clipboard.Reads );

        File.Delete( store.Path );
        Directory.Delete( directory.File( "Source.assets" ), recursive: true );

        pending.SetResult( "original" );
        await ReplayExportTests.WaitForReplay( session );

        using var image = SKBitmap.Decode( directory.File( "replay.gif" ) );
        Assert.NotNull( image );
        Assert.Equal( SKColors.Red, image.GetPixel( image.Width / 2, image.Height / 2 ) );
    }

    [AvaloniaFact]
    public async Task ConfigurationAndDrawingAreCapturedBeforeWaitingForTheClipboard( )
    {
        await ReplayExportTests.RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new ReplayExportTests.ReplayClipboard { Pending = pending };

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        ReplayExportTests.Configure( session, directory.Root );
        session.AddTestScene( );
        var snapshot = session.Snapshot;

        ReplayExportTests.Save( session, CommandNames.ExportReplayGif, copy: true );
        Assert.Equal( 1, clipboard.Reads );

        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with
            {
                Capture = session.Preferences.Authored.Capture with { ScreenshotDirectory = directory.File( "later" ) }
            }
        } );

        session.AddTestScene( );
        pending.SetResult( "original" );
        await ReplayExportTests.WaitForReplay( session );

        Assert.True( File.Exists( directory.File( "replay.gif" ) ) );
        Assert.False( Directory.Exists( directory.File( "later" ) ) );
        Assert.NotSame( snapshot.Document, session.Snapshot.Document );
        Assert.Equal( 2, session.Snapshot.Document.Active.Shapes.Length );
    }
}
