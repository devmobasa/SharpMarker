using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class ToolCliTests
{
    [Theory]
    [InlineData( "record", "pipe" )]
    [InlineData( "verify", ReleaseBundle.Manifest )]
    public async Task AReleaseContainingAFifoIsRefusedWithoutReadingOrWaitingOnIt( string mode, string name )
    {
        using var work = new Workspace( );
        work.Write( ReleaseBundle.Marker, "" );
        Assert.Equal( 0, (await ToolProcess.Run( "mkfifo", [Path.Combine( work.Root, name )], cancellation: TestContext.Current.CancellationToken )).ExitCode );
        var result = await ToolProcess.Run( ToolProcess.Dotnet, [
            Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ),
            "release", mode, "--root", work.Root
        ], timeout: TimeSpan.FromSeconds( 2 ), cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 1, result.ExitCode );
        if ( mode == "record" )
        {
            Assert.Contains( "nonregular", result.Error );
            Assert.False( File.Exists( Path.Combine( work.Root, ReleaseBundle.Manifest ) ) );
        }
    }

    internal static Task<CommandResult> Run( params string[] arguments ) => ToolProcess.Run( ToolProcess.Dotnet,
        [Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ), .. arguments], Workspace.Repository,
        timeout: TimeSpan.FromSeconds( 20 ), cancellation: TestContext.Current.CancellationToken );

    [Fact]
    public async Task ReleaseCommandsReachTheRealRecorderAndRejectTampering( )
    {
        using var work = new Workspace( );
        work.Write( ReleaseBundle.Marker, "" );
        work.Write( "wayscriber", "app" );
        var recorded = await Run( "release", "record", "--root", work.Root );
        Assert.Equal( 0, recorded.ExitCode );
        Assert.True( File.Exists( Path.Combine( work.Root, ReleaseBundle.Manifest ) ) );
        Assert.Equal( 0, (await Run( "release", "verify", "--root", work.Root )).ExitCode );
        work.Write( "owner-note", "must remain" );
        Assert.Equal( 1, (await Run( "release", "verify", "--root", work.Root )).ExitCode );
        Assert.Equal( 2, (await Run( "release", "record", "--root", work.Root, "--unknown" )).ExitCode );
        Assert.Equal( 0, (await Run( "release", "integration", "--root", work.Root, "--launcher", "/tmp/bin/wayscriber" )).ExitCode );
        Assert.True( File.Exists( Path.Combine( work.Root, "integration/wayscriber.service" ) ) );
    }

    [Fact]
    public async Task RecordedPhase5CliPublishesTheMeasuredVerdictAndMissingEvidenceExitsNonzero( )
    {
        using var work = new Workspace( );
        var input = Path.Combine( AppContext.BaseDirectory, "Fixtures", "phase5-runs.json" );
        var output = Path.Combine( work.Root, "receipt.json" );
        var passing = await Run( "validate", "phase5", "--input=" + input, "--output", output );
        Assert.Equal( 0, passing.ExitCode );
        var expected = System.Text.Json.Nodes.JsonNode.Parse(
            File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "Fixtures", "phase5-expected.json" ) ) );

        JsonProof.Equal( expected, System.Text.Json.Nodes.JsonNode.Parse( File.ReadAllText( output ) ) );
        var missing = await Run( "validate", "phase5", "--input", work.Write( "empty.json", "[]" ) );
        Assert.Equal( 1, missing.ExitCode );
        Assert.False( System.Text.Json.Nodes.JsonNode.Parse( missing.Output )!["passed"]!.GetValue<bool>( ) );
    }

    [Theory]
    [InlineData( "release --help", "smtool release integration --root PATH --launcher PATH" )]
    [InlineData( "release record -h", "smtool release record --root PATH" )]
    [InlineData( "daemon --help", "smtool daemon in-use --release-root PATH" )]
    [InlineData( "validate readability --help", "smtool validate readability [--root PATH] [--dotnet PATH] [--shard INDEX/TOTAL]" )]
    [InlineData( "owner-checks --help", "smtool owner-checks run --run-on-desktop --monitor NAME [--output NEW_FOLDER]" )]
    [InlineData( "measure physical --help", "smtool measure physical --run-on-desktop --monitor NAME --resume FOLDER" )]
    public async Task PerCommandHelpPrintsTheUsageOfEachOperationAndSucceeds( string arguments, string usage )
    {
        var result = await Run( arguments.Split( ' ' ) );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( usage, result.Output );
        Assert.Empty( result.Error );
    }

    [Theory]
    [InlineData( "validate readability --binary /bin/true", "--binary" )]
    [InlineData( "release record --root /nonexistent --launcher /nonexistent/wayscriber", "--launcher" )]
    [InlineData( "daemon in-use --release-root /nonexistent --launcher /nonexistent/wayscriber", "--launcher" )]
    [InlineData( "owner-checks prepare --monitor DP-1", "--monitor" )]
    [InlineData( "owner-checks resume-manual --output /nonexistent --monitor DP-1 --runs 10", "--runs" )]
    [InlineData( "measure physical --nested --monitor DP-1", "--monitor" )]
    [InlineData( "measure physical --prepare-only --shapes 10000", "--shapes" )]
    public async Task OptionsThatTheChosenOperationDoesNotUseAreRefused( string arguments, string option )
    {
        var result = await Run( arguments.Split( ' ' ) );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( option, result.Error );
        Assert.Empty( result.Output );
    }

    [Theory]
    [InlineData( "validate readability --shard 0/2" )]
    [InlineData( "validate readability --shard 3/2" )]
    [InlineData( "validate readability --shard nope" )]
    public async Task InvalidReadabilityShardSpecExitsWithUsageCode( string arguments )
    {
        var result = await Run( arguments.Split( ' ' ) );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "Invalid shard", result.Error );
        Assert.Empty( result.Output );
    }

    [Fact]
    public async Task AMissingRequiredOptionIsNamedWithTheOperationsUsage( )
    {
        var result = await Run( "release", "integration", "--root", "/nonexistent" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "Required option: --launcher", result.Error );
        Assert.Contains( "smtool release integration --root PATH --launcher PATH", result.Error );
    }

    [Fact]
    public async Task VersionNamesTheEmbeddedSourceRevision( )
    {
        var result = await Run( "--version" );

        Assert.Equal( 0, result.ExitCode );
        Assert.NotNull( ToolRevision.Current );
        Assert.Equal( "smtool " + ToolRevision.Version, result.Output.Trim( ) );
        Assert.EndsWith( "+" + ToolRevision.Current, result.Output.Trim( ), StringComparison.Ordinal );
    }
}
