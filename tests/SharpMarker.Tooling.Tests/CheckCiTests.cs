using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class CheckCiTests
{
    [Fact]
    public async Task RestoresTheSolutionBeforeBuildingWhenOnlyANewProjectLacksAssets( )
    {
        using var work = new Workspace( );
        var script = work.Write( "tools/check-ci.sh", File.ReadAllText( Path.Combine( Workspace.Repository, "tools/check-ci.sh" ) ) );
        work.Write( "SharpMarker.slnx", """
            <Solution>
              <Project Path="src/SharpMarker.App/SharpMarker.App.csproj" />
              <Project Path="spikes/NewProof/NewProof.csproj" />
            </Solution>
            """ );
        work.Write( "src/SharpMarker.App/obj/project.assets.json", "{}" );
        work.Write( "spikes/NewProof/NewProof.csproj", "<Project />" );
        var stub = work.Write( "dotnet", """
            #!/bin/sh
            set -eu
            case "$1" in
              restore)
                test "$2" = SharpMarker.slnx
                mkdir -p spikes/NewProof/obj
                touch spikes/NewProof/obj/project.assets.json
                ;;
              build)
                test -f spikes/NewProof/obj/project.assets.json || exit 42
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
}
