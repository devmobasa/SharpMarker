using System.Diagnostics;
using System.Net.Sockets;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A stop cancelled while the recorder is asked to finish still ends the recorder, and leaves its take to be offered, so the next start is
/// free. The take once went back to running while the overlay went idle: every later start was refused as a take already under way, the
/// recorder could go on recording until the app closed, and the take was offered only at the next launch.
/// </summary>
public sealed partial class ScreenRecordingTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ACancelledStopEndsTheRecorderAndLeavesItsTakeToOffer( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        // The recorder's socket takes the request and says nothing, so the stop waits for an answer until it is cancelled.
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( stop );
        using ( var silent = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified ) )
        {
            silent.Bind( new UnixDomainSocketEndPoint( Path.Combine( Directory.GetDirectories( Root ).Single( ), "gsr.sock" ) ) );
            silent.Listen( );

            var stopping = recording.StopAsync( Capture, cancel.Token );
            using var asked = await silent.AcceptAsync( stop );
            await cancel.CancelAsync( );

            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => stopping.WaitAsync( TimeSpan.FromSeconds( 5 ), stop ) );
        }

        AssertChildrenExited( );
        Assert.Single( await recording.FindUnfinishedAsync( stop ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
    }

    /// <summary>
    /// A stop cancelled while the take is copied into an MP4 publishes nothing, not even the Matroska file, and keeps the take to be offered:
    /// nobody waits to hear where it went.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AStopCancelledWhileCopyingKeepsTheTakeAndPublishesNothing( )
    {
        var stop = TestContext.Current.CancellationToken;
        var copying = Path.Combine( _folder, "copying" );
        var recording = Recorder( Script( StandIn ), Script( "#!/bin/sh\ntouch \"" + copying + "\"\nexec sleep 30\n" ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
        _ = AnswerStop( );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( stop );

        var stopping = recording.StopAsync( Capture, cancel.Token );
        var copyingWhileStopping = await WaitForCopyAsync( copying, stopping, stop );
        await cancel.CancelAsync( );
        var ended = await Record.ExceptionAsync( ( ) => stopping.WaitAsync( TimeSpan.FromSeconds( 5 ), stop ) );

        Assert.True( copyingWhileStopping, "The stop ended before the copy into an MP4 started, or the copy never started." );
        Assert.IsAssignableFrom<OperationCanceledException>( ended );
        Assert.True( stopping.IsCanceled );
        AssertChildrenExited( );
        Assert.False( Directory.Exists( Saved ) && Directory.EnumerateFileSystemEntries( Saved ).Any( ) );
        Assert.Single( await recording.FindUnfinishedAsync( stop ) );
    }

    /// <summary>
    /// A stop cancelled while it waits for a recorder that answered but has not yet exited ends the recorder, keeps the take to be offered and
    /// never starts saving it: no folder is prepared for it.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AStopCancelledWhileTheRecorderExitsKeepsTheTakeAndNeverSaves( )
    {
        var stop = TestContext.Current.CancellationToken;
        var lingering = StandIn.Replace( "rm -f \"$ipc\"", "rm -f \"$ipc\"\nexec sleep 30", StringComparison.Ordinal );
        var recording = Recorder( Script( lingering ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
        var answered = AnswerStop( );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( stop );

        var stopping = recording.StopAsync( Capture, cancel.Token );
        await answered.WaitAsync( stop );
        await Task.Delay( ReplyReadMilliseconds, stop );
        await cancel.CancelAsync( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => stopping.WaitAsync( TimeSpan.FromSeconds( 5 ), stop ) );
        Assert.True( stopping.IsCanceled );
        AssertChildrenExited( );
        Assert.False( Directory.Exists( Saved ) );
        Assert.Single( await recording.FindUnfinishedAsync( stop ) );
    }

    /// <summary>
    /// Waits, for a bounded time, for the stand-in copy to leave its marker, and answers whether it did while the stop was still under way.
    /// The caller cancels the stop either way, so a stop that stalls before the copy cannot outlive the test.
    /// </summary>
    private static async Task<bool> WaitForCopyAsync( string marker, Task stopping, CancellationToken stop )
    {
        var waited = Stopwatch.StartNew( );
        while ( IsStillWaitingForCopy( marker, stopping, waited ) )
        {
            await Task.Delay( MarkerPollMilliseconds, stop );
        }

        return File.Exists( marker ) && !stopping.IsCompleted;
    }

    private static bool IsStillWaitingForCopy( string marker, Task stopping, Stopwatch waited )
    {
        return !File.Exists( marker ) && !stopping.IsCompleted && waited.ElapsedMilliseconds < MarkerWaitMilliseconds;
    }

    /// <summary>How often the test looks for the copy's start, and how long it looks in all.</summary>
    private const int MarkerPollMilliseconds = 20;

    private const int MarkerWaitMilliseconds = 10_000;

    /// <summary>Long enough for the stop to have read the recorder's answer and begun waiting for it to exit.</summary>
    private const int ReplyReadMilliseconds = 300;
}
