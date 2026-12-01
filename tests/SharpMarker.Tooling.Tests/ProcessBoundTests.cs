using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Collection( "Tooling process resources" )]
[Trait( "Category", "Linux" )]
public sealed class ProcessBoundTests
{
    [Fact]
    public async Task PostExitDrainDeadlineCannotTurnACleanCommandIntoATimeout( )
    {
        var result = await ToolProcess.Run( "/bin/sh", ["-c", "(sleep 2) & printf done; exit 0"], timeout: TimeSpan.FromMilliseconds( 150 ),
            cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "done", result.Output );
    }

    [Fact]
    public async Task OutputCapRefusesUnboundedCaptureAndStopsItsOwnedWriter( )
    {
        await Assert.ThrowsAsync<IOException>( ( ) => ToolProcess.Run( "/bin/sh", ["-c", "yes 123456789 | head -c 4096"], timeout: TimeSpan.FromSeconds( 2 ),
            cancellation: TestContext.Current.CancellationToken, maxCharacters: 128 ) );
    }

    [Fact]
    public async Task FiftyCleanTimeoutCancelledAndCappedRunsDoNotAccumulateDescriptors( )
    {
        // The first run of each kind loads assemblies and starts the runtime's signal and socket engines, which keep descriptors
        // open for the life of the process. Warm them up first, so the baseline does not depend on which tests ran before.
        for ( var index = 0; index < 4; index++ )
        {
            await RunBoundedCommand( index );
        }

        var before = Directory
            .EnumerateFiles( "/proc/self/fd" )
            .Count( );

        for ( var index = 0; index < 50; index++ )
        {
            await RunBoundedCommand( index );
        }

        Assert.InRange( Directory
            .EnumerateFiles( "/proc/self/fd" )
            .Count( ), 0, before + 8 );
    }

    /// <summary>Runs a clean, a timed-out, a cancelled or an output-capped command, in turn by index.</summary>
    private static async Task RunBoundedCommand( int index )
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        if ( index % 4 == 0 )
        {
            Assert.Equal( 0, (await ToolProcess.Run( "/bin/sh", ["-c", "printf ok"], cancellation: cancellation.Token )).ExitCode );
        }
        else if ( index % 4 == 1 )
        {
            await Assert.ThrowsAsync<TimeoutException>( ( ) => ToolProcess.Run( "/bin/sleep", ["2"],
                timeout: TimeSpan.FromMilliseconds( 10 ), cancellation: cancellation.Token ) );
        }
        else if ( index % 4 == 2 )
        {
            cancellation.CancelAfter( TimeSpan.FromMilliseconds( 10 ) );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => ToolProcess.Run( "/bin/sleep", ["2"], cancellation: cancellation.Token ) );
        }
        else
        {
            await Assert.ThrowsAsync<IOException>( ( ) => ToolProcess.Run( "/bin/sh", ["-c", "printf '%0200d' 0"],
                cancellation: cancellation.Token, maxCharacters: 128 ) );
        }
    }
}

[CollectionDefinition( "Tooling process resources", DisableParallelization = true )]
public sealed class ToolingProcessCollection;
