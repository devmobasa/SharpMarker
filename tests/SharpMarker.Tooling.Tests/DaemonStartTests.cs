using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class DaemonStartTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DetachedStartPreservesArgumentsDirectoryAndSessionEnvironment( bool sessionLauncher )
    {
        using var work = new Workspace( );
        var record = Path.Combine( work.Root, "record" );
        var launcher = work.Write( "bin/wayscriber",
            "#!/bin/sh\nprintf '%s|' \"$@\" > \"$RECORD\"; " + "printf '%s|%s' \"$PWD\" \"$SESSION_MARK\" >> \"$RECORD\"\n" );

        var session = work.Write( "bin/uwsm-app", "#!/bin/sh\nshift; exec \"$@\"\n" );
        Assert.Equal( 0, (await ToolProcess.Run( "chmod", ["+x", launcher, session], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var daemon = new DaemonProcess( new( 1, 1, 1, "none", 'S' ), "/unused", ["--daemon", "--session", "", "--mode", "white"],
            new Dictionary<string, string> { ["PATH"] = Path.Combine( work.Root, "bin" ), ["SESSION_MARK"] = "private-session", ["RECORD"] = record },
            work.Root );

        Assert.Equal( sessionLauncher, await DaemonLifecycle.Start( launcher, daemon, sessionLauncher, TestContext.Current.CancellationToken ) );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( !File.Exists( record ) ||
                !File
                    .ReadAllText( record )
                    .EndsWith( "private-session", StringComparison.Ordinal ) )
        {
            await Task.Delay( 10, deadline.Token );
        }

        Assert.Equal( "--daemon|--session||--mode|white|" + work.Root + "|private-session", File.ReadAllText( record ) );
    }
}
