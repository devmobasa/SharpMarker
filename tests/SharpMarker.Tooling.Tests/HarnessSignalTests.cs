using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class HarnessSignalTests
{
    [Theory]
    [InlineData( HarnessSignal.Hangup, 129 )]
    [InlineData( HarnessSignal.Interrupt, 130 )]
    [InlineData( HarnessSignal.Terminate, 143 )]
    [Trait( "Category", "Linux" )]
    public async Task CliSignalInterruptsPreparationAndCleansOwnedWorkers( HarnessSignal signal, int expectedCode )
    {
        using var fixture = new PreparedOwnerFixture( );
        await fixture.Initialize( );
        using var work = new Workspace( );
        var ready = Path.Combine( work.Root, "ready" );
        var sdk = work.Write( "dotnet", "#!/bin/sh\nprintf ready > '" + ready + "'\nsleep 30\n" );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( sdk, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        using var processes = new HarnessProcesses( work.Root, work.Root );
        var child = processes.Spawn( [
            ToolProcess.Dotnet,
            Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ), "owner-checks", "prepare",
            "--root", fixture.Source, "--output", fixture.Output, "--dotnet", sdk
        ], "runner", new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" } );

        var began = System.Diagnostics.Stopwatch.StartNew( );

        // Generous bounds: both waits end as soon as the child is ready or gone, and a loaded host starts and stops processes slowly.
        while ( !File.Exists( ready ) && !child.HasExited && began.Elapsed < TimeSpan.FromSeconds( 30 ) )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( File.Exists( ready ), File.ReadAllText( processes.TracePath( "runner" ) ) );
        processes.Signal( child, signal );
        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 30 ), TestContext.Current.CancellationToken );

        Assert.Equal( expectedCode, child.ExitCode );
    }

    [Fact]
    public async Task TheTimeLimitCancelsWorkWithoutWaitingForAProcessSignal( )
    {
        using var budget = new SignalBudget( TimeSpan.FromMilliseconds( 20 ), TestContext.Current.CancellationToken );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => Task.Delay( TimeSpan.FromSeconds( 2 ), budget.Token ) );
    }
}
