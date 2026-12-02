using SharpMarker.Services.Images;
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
        // Long enough for a loaded machine to start the window and the runner to read its ready line; the window then outlives it.
        var startupDeadline = TimeSpan.FromSeconds( 2 );
        using var tool = new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\n" +
                                          "while [ ! -e \"$0.close\" ]; do sleep .05; done\nexit 0\n" );

        var task = new ConfiguratorRunner( CompanionWording.About, startupDeadline ).RunAsync( new( tool.Path, [] ),
            TestContext.Current.CancellationToken );

        var until = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( !File.Exists( tool.Path + ".ready" ) && DateTime.UtcNow < until )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        // The runner started its deadline before the window could report ready, so the deadline has passed once this delay ends.
        await Task.Delay( startupDeadline + TimeSpan.FromMilliseconds( 200 ), TestContext.Current.CancellationToken );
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
