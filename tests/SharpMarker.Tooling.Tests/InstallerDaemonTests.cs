using System.Diagnostics;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class InstallerDaemonTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task InstallerRestartsOnlyItsDaemonOrPreservesItsInUseReleaseWhenRestartIsDisabled( bool noRestart )
    {
        using var fixture = new InstallerFixture( );
        await fixture.Prepare( );
        var old = fixture.Work.Write( "prefix/lib/wayscriber/releases/release.previous/wayscriber", "" );
        File.Copy( "/bin/sh", old, overwrite: true );
        fixture.Work.Write( "prefix/lib/wayscriber/releases/release.previous/" + ReleaseBundle.Marker, "" );
        var sessionLauncher = fixture.Work.Write( "session-bin/uwsm-app", "#!/bin/sh\nprintf '%s|' \"$@\" > \"$SESSION_RECORD\"\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", old, sessionLauncher], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var saved = fixture.Work.Root + "/saved";
        var ready = fixture.Work.Root + "/ready";
        var record = fixture.Work.Root + "/session-record";
        var start = new ProcessStartInfo( old ) { UseShellExecute = false, WorkingDirectory = fixture.Work.Root };
        start.Environment.Clear( );
        start.Environment["PATH"] = Path.GetDirectoryName( sessionLauncher ) + ":/usr/bin:/bin";
        start.Environment["SESSION_RECORD"] = record;
        foreach ( var argument in new[]
                 {
                     "-c", "trap 'printf saved > \"$2\"; exit 0' TERM; printf ready > \"$1\"; while :; do sleep .05; done", "wayscriber", ready, saved,
                     "--daemon", "--mode", "white"
                 } )
        {
            start.ArgumentList.Add( argument );
        }

        using var child = Process.Start( start )!;
        var proc = new ProcReader( );
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 30 ) );
            while ( !File.Exists( ready ) )
            {
                await Task.Delay( 10, deadline.Token );
            }

            if ( noRestart )
            {
                fixture.Environment["WAYSCRIBER_NO_RESTART"] = "1";
            }

            var result = await fixture.Install( );
            Assert.True( result.ExitCode == 0, result.Output + result.Error );
            if ( noRestart )
            {
                Assert.False( child.HasExited );
                Assert.False( File.Exists( saved ) );
                Assert.Contains( "WAYSCRIBER_NO_RESTART=1", result.Output );
                Assert.Equal( 0, (await fixture.Install( "--prune" )).ExitCode );
                Assert.True( File.Exists( old ) );
            }
            else
            {
                await child.WaitForExitAsync( deadline.Token );
                Assert.Equal( "saved", File.ReadAllText( saved ) );
                var arguments = File.ReadAllText( record );
                Assert.StartsWith( "--|" + fixture.Launcher + "|-c|", arguments );
                Assert.EndsWith( "|--daemon|--mode|white|", arguments );
                Assert.Contains( "did not report running", result.Output );
                Assert.Contains( "needs the manual restart", result.Error );
            }
        }
        finally
        {
            var identity = proc.Identity( child.Id );
            if ( identity is not null )
            {
                await new DaemonLifecycle( proc ).Stop( identity, TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken );
            }

            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
            }

            await child.WaitForExitAsync( TestContext.Current.CancellationToken );
        }
    }
}
