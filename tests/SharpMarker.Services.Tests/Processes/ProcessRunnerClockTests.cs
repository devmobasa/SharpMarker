using System.Text;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Every limit of a run is measured on the runner's clock. Under a clock that stands still a helper may take as long as the machine needs,
/// so a test that is not about a limit cannot fail on a busy one.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ProcessRunnerClockTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 20 );

    private static readonly TimeSpan Instant = TimeSpan.FromMilliseconds( 1 );

    [Fact]
    public async Task ARunEndsAtItsDeadlineOnTheGivenClock( )
    {
        using var tool = new StandInTool( "exec sleep 60\n" );
        var clock = ManualTimeProvider.Still( );
        var run = new ProcessRunner( clock ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 10 ) ),
            cancellationToken: TestContext.Current.CancellationToken );

        AssertArmed( clock, TimeSpan.FromSeconds( 10 ) );
        clock.Advance( TimeSpan.FromSeconds( 10 ) - Instant );
        AssertArmed( clock, Instant );
        clock.Advance( Instant );

        Assert.Equal( ProcessFailure.Timeout, (await run).Failure );
    }

    [Fact]
    public async Task AReadyHelperExchangesItsStartupDeadlineForTheFullOneOnTheGivenClock( )
    {
        using var tool = new StandInTool( "echo ready\nexec sleep 60\n" );
        var clock = ManualTimeProvider.Still( );
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 30 ), StartupDeadline: TimeSpan.FromSeconds( 2 ) );
        var run = new ProcessRunner( clock ).RunAsync( tool.Path, [], limits, ready: IsReady, cancellationToken: TestContext.Current.CancellationToken );

        AssertArmed( clock, TimeSpan.FromSeconds( 30 ) );
        clock.Advance( TimeSpan.FromSeconds( 2 ) );
        AssertArmed( clock, TimeSpan.FromSeconds( 28 ) );
        clock.Advance( TimeSpan.FromSeconds( 28 ) );

        Assert.Equal( ProcessFailure.Timeout, (await run).Failure );
    }

    /// <summary>A child the helper leaves behind keeps its output open; that pipe is read for half a second more, on the same clock.</summary>
    [Fact]
    public async Task APipeLeftOpenIsReadForItsWindowOnTheGivenClock( )
    {
        using var tool = new StandInTool( "echo done\nsleep 5 &\nexit 0\n" );
        var clock = ManualTimeProvider.Still( );
        var printed = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );

        bool Printed( ReadOnlyMemory<byte> bytes )
        {
            printed.TrySetResult( );

            return false;
        }

        var run = new ProcessRunner( clock ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 60 ) ), ready: Printed,
            cancellationToken: TestContext.Current.CancellationToken );

        // The window ends the reading, so a busy machine must have read the line before the clock moves.
        await printed.Task.WaitAsync( Patience, TestContext.Current.CancellationToken );
        AssertArmed( clock, TimeSpan.FromMilliseconds( 500 ) );
        clock.Advance( TimeSpan.FromMilliseconds( 500 ) );
        var result = await run;

        Assert.True( result.Success, result.Failure + ": " + result.Error );
        Assert.Equal( "done\n", result.Text );
    }

    private static bool IsReady( ReadOnlyMemory<byte> bytes ) => Encoding.UTF8.GetString( bytes.Span ).Contains( "ready", StringComparison.Ordinal );

    /// <summary>Waits until the clock holds a limit with this long to go; the run arms it in its own time.</summary>
    private static void AssertArmed( ManualTimeProvider clock, TimeSpan remaining ) =>
        Assert.True( SpinWait.SpinUntil( ( ) => clock.ArmedTimers( ).Contains( remaining ), Patience ), $"No limit of {remaining} is armed." );
}
