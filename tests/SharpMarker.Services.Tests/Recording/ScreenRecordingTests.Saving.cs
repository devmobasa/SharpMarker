using System.Collections.Immutable;
using SharpMarker.Services.Recording;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A take being saved is no leftover: a recovery refresh while ffmpeg copies it does not offer it, and a discard does not delete it. The take
/// once went back to idle before the copy, so the card offered it while it was saved, and discarding it deleted the files being copied: the
/// stop then failed and the recording was lost.
/// </summary>
public sealed partial class ScreenRecordingTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ATakeBeingSavedIsNeitherOfferedNorDiscarded( )
    {
        var stop = TestContext.Current.CancellationToken;
        var copying = Path.Combine( _folder, "copying" );
        var release = Path.Combine( _folder, "release" );
        var recording = Recorder( Script( StandIn ), Script( HeldMuxer( copying, release ) ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
        _ = AnswerStop( );

        var stopping = recording.StopAsync( Capture, stop );
        var (copyingWhileStopping, offered) = await LookForLeftoversWhileCopyingAsync( recording, copying, release, stopping, stop );
        var saved = await stopping.WaitAsync( TimeSpan.FromSeconds( 10 ), stop );

        Assert.True( copyingWhileStopping, "The stop ended before the copy into an MP4 started, or the copy never started." );
        Assert.Empty( offered );
        Assert.Equal( ".mp4", Path.GetExtension( saved.Path ) );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Empty( Directory.GetDirectories( Root ) );
    }

    /// <summary>
    /// Once the held copy has started, looks for leftovers and discards them, then lets the copy go. When a step throws, it lets the copy go
    /// and waits for the stop before the failure goes on.
    /// </summary>
    private static async Task<(bool Copying, ImmutableArray<RecordingTake> Offered)> LookForLeftoversWhileCopyingAsync( ScreenRecording recording,
        string copying, string release, Task stopping, CancellationToken stop )
    {
        try
        {
            var copyingWhileStopping = await WaitForCopyAsync( copying, stopping, stop );
            var offered = await recording.FindUnfinishedAsync( stop );
            await recording.DiscardAsync( stop );
            File.WriteAllText( release, "" );

            return (copyingWhileStopping, offered);
        }
        catch ( Exception )
        {
            // The copy is let go and the stop waited for, so a failed step leaves nothing running when the fixture deletes the take.
            Record.Exception( ( ) => File.WriteAllText( release, "" ) );
            await Record.ExceptionAsync( ( ) => stopping );

            throw;
        }
    }

    /// <summary>
    /// Leaves its marker and waits, ten seconds at most, to be let go; then copies its input to its last argument, as ffmpeg copies the
    /// streams into the MP4. Never let go, it fails, so a test that ran too slowly cannot pass on the MP4 of a copy nothing held.
    /// </summary>
    private static string HeldMuxer( string marker, string release ) => $$"""
        #!/bin/sh
        touch "{{marker}}"
        waited=0
        while [ ! -f "{{release}}" ] && [ $waited -lt 500 ]; do sleep 0.02; waited=$((waited + 1)); done
        [ -f "{{release}}" ] || exit 1
        for last; do :; done
        cp "$6" "$last"
        """;
}
