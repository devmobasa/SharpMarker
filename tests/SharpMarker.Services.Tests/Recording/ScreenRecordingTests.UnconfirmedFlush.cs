using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A take published into the screenshot folder whose flush then failed is saved, with a warning. When it was muxed, the take still holds
/// its Matroska file, which is kept and offered again: a second copy is worth more than a recording lost to a disk in trouble. When it was
/// not, the take holds no video and its folder goes. The stop once failed although the file was in the folder, and a muxed take was
/// saved a second time when it was offered.
/// </summary>
public sealed partial class ScreenRecordingTests
{
    /// <summary>Copies its input to its last argument, as ffmpeg copies the streams into the MP4.</summary>
    private const string CopyingMuxer = """
        #!/bin/sh
        for last; do :; done
        cp "$6" "$last"
        """;

    private static FileOperations Unflushed => FileOperations.Durable with { FlushDirectory = _ => throw new IOException( "Flush failed" ) };

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AMuxedTakeWhoseFolderFlushFailedIsSavedAndKeptToOfferAgain( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Unconfirmed( Script( CopyingMuxer ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        await asked;

        Assert.Equal( ".mp4", Path.GetExtension( saved.Path ) );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Equal( "Recording saved, but the folder could not be confirmed on disk. A copy is kept and will be offered again.",
            saved.Notice.Format( UiText.English ) );
        Assert.Single( await recording.FindUnfinishedAsync( stop ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeNotMuxedWhoseFolderFlushFailedIsSavedAndItsEmptyFolderRemoved( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Unconfirmed( NoMuxer );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var asked = AnswerStop( );
        var saved = await recording.StopAsync( Capture, stop );
        await asked;

        Assert.Equal( ".mkv", Path.GetExtension( saved.Path ) );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Equal( "Recording saved, but the folder could not be confirmed on disk.", saved.Notice.Format( UiText.English ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>A recording whose saves move their file into the screenshot folder and then fail to flush it.</summary>
    private ScreenRecording Unconfirmed( string muxer )
    {
        var recording = new ScreenRecording( Root, new ProcessRunner( ), Script( StandIn ), muxer, new CaptureFileSaver( Unflushed ) );
        _recordings.Add( recording );

        return recording;
    }
}
