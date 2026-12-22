using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ConfiguratorRunnerTests
{
    [Theory]
    [InlineData( "printf '{\"event\":\"ready\"}\\n'\nexit 0\n", true )]
    [InlineData( "exit 0\n", false )]
    [InlineData( "printf '{\"event\":\"ready\"}\\n'\nexit 2\n", false )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ASuccessfulEditorMustReportReadyAndExitCleanly( string body, bool success )
    {
        using var tool = new StandInTool( body );
        var result = await new ConfiguratorRunner( ).RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );
        Assert.Equal( success, result.Failure?.Format( UiText.English ) is null );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task OwnerCancellationClosesTheLivenessPipeAndAllowsTheEditorToExit( )
    {
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\nread line || true\nsleep .1\ntouch \"$0.closed\"\n" );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var task = new ConfiguratorRunner( ).RunAsync( new( tool.Path, [] ), stop.Token );
        var until = DateTime.UtcNow + TimeSpan.FromSeconds( 5 );
        while ( !File.Exists( tool.Path + ".ready" ) && DateTime.UtcNow < until )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        try
        {
            Assert.True( File.Exists( tool.Path + ".ready" ) );
        }
        finally
        {
            stop.Cancel( );
        }

        var result = await task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( "Settings canceled", result.Failure?.Format( UiText.English ) );
        Assert.True( File.Exists( tool.Path + ".closed" ), "The editor must receive EOF and finish before being killed" );
    }

    [Theory]
    [InlineData( "printf '{\"event\":\"failed\",\"reason\":\"no display\"}\\n'\nexit 1\n", "About window failed: no display" )]
    [InlineData( "exit 0\n", "About window could not complete: exit 0" )]
    [InlineData( "printf '{\"event\":\"ready\"}\\n'\nexit 3\n", "About window could not complete: exit 3" )]
    [Trait( "Category", "Linux" )]
    public async Task AboutResultsNameTheAboutWindow( string body, string expected )
    {
        using var tool = new StandInTool( body );

        var result = await new ConfiguratorRunner( CompanionWording.About ).RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );

        Assert.Equal( expected, result.Failure?.Format( UiText.English ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ACompanionThatNeverReportsReadyIsStoppedAtItsStartupDeadline( )
    {
        using var tool = new StandInTool( "sleep 30\n" );
        var started = System.Diagnostics.Stopwatch.StartNew( );

        var result = await new ConfiguratorRunner( CompanionWording.About, TimeSpan.FromMilliseconds( 300 ) ).RunAsync( new( tool.Path, [] ),
            TestContext.Current.CancellationToken );

        Assert.Equal( "About window could not complete: Timeout", result.Failure?.Format( UiText.English ) );
        Assert.True( started.Elapsed < TimeSpan.FromSeconds( 10 ), "The startup deadline, not the companion, ended the wait" );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AReadyAboutWindowIsWaitedForWithoutTheStartupDeadline( )
    {
        // The clock stands still, so a loaded machine may take its time to start the window and to read its ready line.
        var startupDeadline = TimeSpan.FromSeconds( 2 );
        var patience = TimeSpan.FromSeconds( 20 );
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\nwhile [ ! -e \"$0.close\" ]; do sleep .05; done\nexit 0\n" );
        var clock = ManualTimeProvider.Still( );
        var reported = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var runner = new ConfiguratorRunner( CompanionWording.About, startupDeadline, receivedLine: _ => reported.TrySetResult( ),
            runner: new ProcessRunner( clock ) );

        var task = runner.RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );
        await reported.Task.WaitAsync( patience, TestContext.Current.CancellationToken );

        // The deadline was armed before the window could report ready, and goes once its line is read.
        Assert.True( SpinWait.SpinUntil( ( ) => clock.ArmedTimers( ).Count == 0, patience ), "The startup deadline outlived the ready line." );
        clock.Advance( startupDeadline * 2 );
        await File.WriteAllTextAsync( tool.Path + ".close", "", TestContext.Current.CancellationToken );

        var result = await task.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
        Assert.Equal( new CompanionResult( null ), result );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task CancelingAnOpenAboutWindowClosesItsOwnerPipeAndSaysSo( )
    {
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\nread line || true\ntouch \"$0.closed\"\n" );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var task = new ConfiguratorRunner( CompanionWording.About ).RunAsync( new( tool.Path, [] ), stop.Token );
        var until = DateTime.UtcNow + TimeSpan.FromSeconds( 5 );
        while ( !File.Exists( tool.Path + ".ready" ) && DateTime.UtcNow < until )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        stop.Cancel( );

        var result = await task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( "About canceled", result.Failure?.Format( UiText.English ) );
        Assert.Null( result.ClipboardText );
        Assert.True( File.Exists( tool.Path + ".closed" ), "The About window must see its owner pipe end" );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ClipboardTextTheWindowStillOwnedIsHandedBackAfterANormalClose( )
    {
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\n" +
                                          "printf '{\"event\":\"clipboard\",\"text\":\"Wayscriber\\\\nVersion: 0.1.0\"}\\n'\nexit 0\n" );

        var result = await new ConfiguratorRunner( CompanionWording.About ).RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );

        Assert.Equal( new CompanionResult( null, "Wayscriber\nVersion: 0.1.0" ), result );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AFailedWindowHandsNothingBack( )
    {
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\nprintf '{\"event\":\"clipboard\",\"text\":\"0.1.0\"}\\n'\nexit 1\n" );

        var result = await new ConfiguratorRunner( CompanionWording.About ).RunAsync( new( tool.Path, [] ), TestContext.Current.CancellationToken );

        Assert.Equal( "About window could not complete: exit 1", result.Failure?.Format( UiText.English ) );
        Assert.Null( result.ClipboardText );
    }
}
