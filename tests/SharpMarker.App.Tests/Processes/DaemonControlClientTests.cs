using System.Diagnostics;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class DaemonControlClientTests
{
    private const int ValidStartupSeconds = 6;

    private const int PollMilliseconds = 10;

    [Fact( Timeout = 20_000 )]
    public async Task AValidClientCanOutliveThePreviousFiveSecondCutoff( )
    {
        using var tool = new StandInTool( $"sleep {ValidStartupSeconds}\nprintf accepted\n" );
        using var client = Start( tool );
        try
        {
            await DaemonControlClient.WaitAsync( client, ( ) => "owner startup", TestContext.Current.CancellationToken );

            Assert.Equal( 0, client.ExitCode );
        }
        finally
        {
            await Stop( client );
        }
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnUnfinishedClientIsJoinedAndItsDiagnosticsArePreserved( bool cancel )
    {
        using var tool = new StandInTool( "printf 'client stdout'\nprintf 'client stderr' >&2\ntouch \"$0.ready\"\nexec sleep 60\n" );
        using var client = Start( tool );
        try
        {
            while ( !File.Exists( tool.Path + ".ready" ) )
            {
                await Task.Delay( PollMilliseconds, TestContext.Current.CancellationToken );
            }

            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            if ( cancel )
            {
                stop.Cancel( );
            }

            Func<string> diagnostics = ( ) => "owner phase: startup";
            var failure = await Record.ExceptionAsync( ( ) => DaemonControlClient.WaitAsync( client, diagnostics, stop.Token, TimeSpan.Zero ) );

            Assert.NotNull( failure );
            Assert.True( client.HasExited, "The fixture returned without reaping its timed-out control client." );
            Assert.Contains( "client stdout", failure.Message, StringComparison.Ordinal );
            Assert.Contains( "client stderr", failure.Message, StringComparison.Ordinal );
            Assert.Contains( "owner phase: startup", failure.Message, StringComparison.Ordinal );
            if ( cancel )
            {
                Assert.IsAssignableFrom<OperationCanceledException>( failure );
            }
            else
            {
                Assert.IsType<TimeoutException>( failure );
            }
        }
        finally
        {
            await Stop( client );
        }
    }

    private static Process Start( StandInTool tool ) => Process.Start( new ProcessStartInfo( tool.Path )
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    } )!;

    private static async Task Stop( Process child )
    {
        if ( !child.HasExited )
        {
            child.Kill( entireProcessTree: true );
        }

        await child.WaitForExitAsync( CancellationToken.None );
    }
}
