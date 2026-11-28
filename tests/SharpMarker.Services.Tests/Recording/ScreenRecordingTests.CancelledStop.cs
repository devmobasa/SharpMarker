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
}
