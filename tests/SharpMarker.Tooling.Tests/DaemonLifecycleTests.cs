using System.Diagnostics;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class DaemonLifecycleTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task StopLetsTheDaemonSaveAndNeverEscalatesWhenItIgnoresTerm( bool ignore )
    {
        using var work = new Workspace( );
        var saved = Path.Combine( work.Root, "saved" );
        var ready = Path.Combine( work.Root, "ready" );
        var script = ignore ? "trap '' TERM;" : "trap 'printf saved > \"$1\"; exit 0' TERM;";
        var start = new ProcessStartInfo( "/bin/sh" ) { UseShellExecute = false };
        foreach ( var argument in new[] { "-c", script + " printf ready > \"$2\"; while :; do sleep .05; done", "probe", saved, ready } )
        {
            start.ArgumentList.Add( argument );
        }

        using var child = Process.Start( start )!;
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
            while ( !File.Exists( ready ) )
            {
                await Task.Delay( 10, deadline.Token );
            }

            var reader = new ProcReader( );
            var lifecycle = new DaemonLifecycle( reader );
            var identity = reader.Identity( child.Id )!;
            Assert.True( await lifecycle.Stop( identity with { Started = "stale" }, TimeSpan.FromMilliseconds( 100 ), deadline.Token ) );
            Assert.False( child.HasExited );
            Assert.False( File.Exists( saved ) );
            var stopped = await lifecycle.Stop( identity, TimeSpan.FromMilliseconds( ignore ? 200 : 2000 ), deadline.Token );
            Assert.Equal( !ignore, stopped );
            if ( ignore )
            {
                Assert.False( child.HasExited );
                Assert.False( File.Exists( saved ) );
            }
            else
            {
                await child.WaitForExitAsync( deadline.Token );
                Assert.Equal( "saved", File.ReadAllText( saved ) );
                Assert.Equal( 0, child.ExitCode );
            }
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
            }

            await child.WaitForExitAsync( TestContext.Current.CancellationToken );
        }
    }

    [Fact]
    public async Task WithoutPidfdANumericSignalIsSentOnlyWhileThePidKeepsItsRecordedIdentity( )
    {
        using var child = Process.Start( new ProcessStartInfo( "/bin/sleep", "30" ) { UseShellExecute = false } )!;
        try
        {
            var reader = new ProcReader( );
            var identity = reader.Identity( child.Id )!;

            var reused = identity with { Started = "stale" };
            var otherSession = identity with { Session = identity.Session + 1 };

            Assert.False( ProcessSignal.SignalRechecked( reused, 15, reader ) );
            Assert.False( ProcessSignal.SignalRechecked( otherSession, 15, reader ) );
            await Task.Delay( 100, TestContext.Current.CancellationToken );
            Assert.False( child.HasExited );

            Assert.True( ProcessSignal.SignalRechecked( identity, 15, reader ) );
            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

            Assert.False( ProcessSignal.SignalRechecked( identity, 15, reader ) );
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( );
            }
        }
    }
}
