namespace SharpMarker.Services.Tests;

/// <summary>
/// A state folder deep enough that a take's socket path no longer fits a socket address, as long profiles are. The recorder cannot be
/// asked to stop there, so it is ended instead: a stop saves the take and leaves the next start free, and closing ends the recorder,
/// which would otherwise go on recording after the app, as it is started to survive its parent.
/// </summary>
public sealed partial class ScreenRecordingTests
{
    /// <summary>The longest path a Unix socket address holds on Linux, without its terminating zero.</summary>
    private const int SocketPathBytes = 107;

    private string DeepRoot => Path.Combine( _folder, new string( 'd', SocketPathBytes ), "takes" );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AStopThatCannotReachADeepTakesSocketEndsTheRecorderAndFreesTheNextStart( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ), root: DeepRoot );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        var saved = await recording.StopAsync( Capture, stop ).WaitAsync( TimeSpan.FromSeconds( 5 ), stop );

        Assert.True( File.Exists( saved.Path ) );
        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ClosingEndsARecorderWhoseDeepTakesSocketCannotBeReached( )
    {
        var stop = TestContext.Current.CancellationToken;
        var recording = Recorder( Script( StandIn ), root: DeepRoot );

        Assert.Null( await StartAsync( recording, false, ( ) => { }, stop ) );

        await recording.EndForShutdownAsync( ).WaitAsync( TimeSpan.FromSeconds( 5 ), stop );

        AssertChildrenExited( );
    }
}
