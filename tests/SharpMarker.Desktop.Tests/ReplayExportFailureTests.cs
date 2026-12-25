using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.Desktop.Tests;

public sealed class ReplayExportFailureTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnUnknownOrFailedInitialClipboardIdentityStillSavesWithoutCopying( bool throws )
    {
        await ReplayExportTests.RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );
        var clipboard = new ReplayExportTests.ReplayClipboard { Before = null, ReadFails = throws };

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        ReplayExportTests.Configure( session, directory.Root );

        session.AddTestScene( );

        ReplayExportTests.Save( session, CommandNames.ExportReplayGif, copy: true );
        await ReplayExportTests.WaitForReplay( session );

        Assert.True( File.Exists( directory.File( "replay.gif" ) ) );
        Assert.Null( clipboard.Written );
        Assert.Equal( ActivityState.Done, session.Controller.State.Operations.History[0].State );

        ReplayExportTests.AssertCopyNotice( session, ClipboardFileResult.Failed );
    }

    [AvaloniaTheory]
    [InlineData( ReplayFormat.Mp4 )]
    [InlineData( ReplayFormat.Gif )]
    public async Task MissingEncoderFailsAndRemovesTemporaryFilesWithoutCopying( ReplayFormat format )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );
        var clipboard = new ReplayExportTests.ReplayClipboard( );

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        ReplayExportTests.Configure( session, directory.Root );
        session.CreateReplayExporter = ( ) => new ReplayExportService( new PreviewProcessRunner( ), encoder: directory.File( "missing-encoder" ) );

        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var command = format == ReplayFormat.Gif ? CommandNames.ExportReplayGif : CommandNames.ExportReplayMp4;

        ReplayExportTests.Save( session, command, copy: true );
        await ReplayExportTests.WaitForReplay( session );

        Assert.Empty( Directory.GetFiles( directory.Root ) );
        Assert.Null( clipboard.Written );
        Assert.Equal( ActivityState.Failed, session.Controller.State.Operations.History[0].State );
        Assert.Contains( session.Controller.Build( ), node => node.Payload is WidgetVisual visual &&
            visual.Label.Contains( "ffmpeg", StringComparison.OrdinalIgnoreCase ) );
        Assert.Same( snapshot.Document, session.Snapshot.Document );
    }

    [AvaloniaFact]
    public async Task AnUnwritableDestinationFailsWithoutCopying( )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );
        var clipboard = new ReplayExportTests.ReplayClipboard( );

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );

        var blocker = directory.File( "file" );
        File.WriteAllText( blocker, "keep" );

        ReplayExportTests.Configure( session, blocker );
        session.AddTestScene( );

        ReplayExportTests.Save( session, CommandNames.ExportReplayMp4, copy: true );
        await ReplayExportTests.WaitForReplay( session );

        Assert.Equal( "keep", File.ReadAllText( blocker ) );
        Assert.Null( clipboard.Written );
        Assert.Equal( ActivityState.Failed, session.Controller.State.Operations.History[0].State );
    }

    [AvaloniaFact]
    public async Task DeadlineRejectsLateWorkWithoutPublishing( )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new ReplayExportTests.ReplayClipboard { Pending = pending };
        var time = new ReadinessTestTime( );

        using var session = new PreviewSession( new PreviewSessionServices { Time = time, ShapeClipboard = clipboard } );
        ReplayExportTests.Configure( session, directory.Root );
        session.AddTestScene( );

        ReplayExportTests.Save( session, CommandNames.ExportReplayGif, copy: true );
        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ReplayExport ) );
        time.Advance( Timing.ReplayDeadlineMilliseconds );
        EditingTestHost.Pump( );
        pending.SetResult( "original" );
        await ReplayExportTests.WaitForReplay( session );

        Assert.Empty( Directory.GetFiles( directory.Root ) );
        Assert.Null( clipboard.Written );
        Assert.Equal( 0, time.ActiveTimers );
    }

    private static class Timing
    {
        internal const int ReplayDeadlineMilliseconds = 900_001;
    }
}
