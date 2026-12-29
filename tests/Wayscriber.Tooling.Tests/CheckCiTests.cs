using Wayscriber.Tooling;

namespace Wayscriber.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class CheckCiTests
{
    [Fact]
    public async Task RestoresTheSolutionBeforeBuildingWhenOnlyANewProjectLacksAssets( )
    {
        using var work = new Workspace( );
        var script = work.Write( "tools/check-ci.sh", File.ReadAllText( Path.Combine( Workspace.Repository, "tools/check-ci.sh" ) ) );
        work.Write( "Wayscriber.slnx", """
            <Solution>
              <Project Path="src/Wayscriber.App/Wayscriber.App.csproj" />
              <Project Path="tools/NewProof/NewProof.csproj" />
            </Solution>
            """ );
        work.Write( "src/Wayscriber.App/obj/project.assets.json", "{}" );
        work.Write( "tools/NewProof/NewProof.csproj", "<Project />" );
        var stub = work.Write( "dotnet", """
            #!/bin/sh
            set -eu
            case "$1" in
              restore)
                test "$2" = Wayscriber.slnx
                mkdir -p tools/NewProof/obj
                touch tools/NewProof/obj/project.assets.json
                ;;
              build)
                test -f tools/NewProof/obj/project.assets.json || exit 42
                exit 43
                ;;
            esac
            """ );
        var cancellation = TestContext.Current.CancellationToken;
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", stub], cancellation: cancellation )).ExitCode );

        var result = await ToolProcess.Run( "/bin/sh", [script], work.Root, new Dictionary<string, string> { ["DOTNET"] = stub },
            timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation );

        Assert.True( result.ExitCode == 43, result.Output + result.Error );
        Assert.Contains( "Restore", result.Output, StringComparison.Ordinal );
    }

    [Fact]
    public async Task FastModeRunsTheExpectedChecksInOrderAndSkipsFullSuites( )
    {
        using var work = new Workspace( );
        var script = work.Write( "tools/check-ci.sh", File.ReadAllText( Path.Combine( Workspace.Repository, "tools/check-ci.sh" ) ) );
        var logPath = Path.Combine( work.Root, "commands.log" );
        var dotnetStub = work.Write( "dotnet", $$"""
            #!/bin/sh
            set -eu
            printf 'dotnet %s\n' "$*" >> '{{logPath}}'
            """ );

        var gitStub = work.Write( "git", $$"""
            #!/bin/sh
            set -eu
            if [ "${1:-}" = "hash-object" ]; then
              printf '4b825dc642cb6eb9a060e54bf8d69288fbee4904\n'
              exit 0
            fi
            printf 'git %s\n' "$*" >> '{{logPath}}'
            """ );

        var cancellation = TestContext.Current.CancellationToken;
        Assert.Equal( 0, (await ToolProcess.Run( "/bin/chmod", ["755", dotnetStub, gitStub], cancellation: cancellation )).ExitCode );

        var result = await ToolProcess.Run( "/bin/sh", [script, "--fast"], work.Root, new Dictionary<string, string> { ["DOTNET"] = dotnetStub },
            timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation );

        Assert.True( result.ExitCode == 0, result.Output + result.Error );

        var lines = File.ReadAllLines( logPath );
        Assert.Equal( 8, lines.Length );
        Assert.StartsWith( "dotnet restore Wayscriber.slnx", lines[0], StringComparison.Ordinal );
        Assert.StartsWith( "dotnet build Wayscriber.slnx -c Release --no-restore -warnaserror", lines[1], StringComparison.Ordinal );
        Assert.StartsWith( "dotnet test tests/Wayscriber.Architecture.Tests -c Release --no-build --no-restore", lines[2], StringComparison.Ordinal );
        Assert.Contains( "i18n inventory", lines[3], StringComparison.Ordinal );
        Assert.Contains( "--check", lines[3], StringComparison.Ordinal );
        Assert.StartsWith( "dotnet format Wayscriber.slnx --no-restore --verify-no-changes --diagnostics IMPORTS", lines[4], StringComparison.Ordinal );
        Assert.StartsWith( "git diff --check 4b825dc642cb6eb9a060e54bf8d69288fbee4904 HEAD", lines[5], StringComparison.Ordinal );
        Assert.Equal( "git diff --check", lines[6] );
        Assert.Equal( "git diff --cached --check", lines[7] );
    }

    [Theory]
    [InlineData( "--fast", "--native" )]
    [InlineData( "--native", "--fast" )]
    public async Task FastAndNativeFlagsAreMutuallyExclusive( string first, string second )
    {
        using var work = new Workspace( );
        var script = work.Write( "tools/check-ci.sh", File.ReadAllText( Path.Combine( Workspace.Repository, "tools/check-ci.sh" ) ) );
        var cancellation = TestContext.Current.CancellationToken;

        var result = await ToolProcess.Run( "/bin/sh", [script, first, second], work.Root,
            timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation );

        Assert.Equal( 2, result.ExitCode );
        Assert.Contains( "--fast", result.Error, StringComparison.Ordinal );
        Assert.Contains( "--native", result.Error, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "--help" )]
    [InlineData( "-h" )]
    public async Task HelpFlagPrintsUsageAndExitsZero( string flag )
    {
        using var work = new Workspace( );
        var script = work.Write( "tools/check-ci.sh", File.ReadAllText( Path.Combine( Workspace.Repository, "tools/check-ci.sh" ) ) );
        var cancellation = TestContext.Current.CancellationToken;

        var result = await ToolProcess.Run( "/bin/sh", [script, flag], work.Root,
            timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "--fast", result.Output, StringComparison.Ordinal );
        Assert.Contains( "--native", result.Output, StringComparison.Ordinal );
    }
}
