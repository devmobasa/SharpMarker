using Wayscriber.Tooling;

namespace Wayscriber.Tooling.Tests;

/// <summary>A release archive publishes its binaries exactly as <c>install-local.sh</c> publishes the ones the owner installs.</summary>
public sealed class NativePublishTests
{
    private const string Project = "PROJECT";

    private const string Runtime = "RUNTIME";

    private const string Output = "OUTPUT";

    [Fact]
    public void BothPublishesOfInstallLocalUseTheReleasesArguments( )
    {
        var script = File.ReadAllText( Path.Combine( Workspace.Repository, "install-local.sh" ) );
        var publishes = Publishes( script );

        Assert.Equal( 2, publishes.Count );
        Assert.All( publishes, publish => Assert.Equal( NativePublish.Arguments( Project, Runtime, Output ), publish ) );
        Assert.Contains( $"project_path=\"$script_dir/{NativePublish.AppProject}\"", script );
        Assert.Contains( $"\"$script_dir/{NativePublish.ConfiguratorProject}\"", script );
        Assert.Contains( "'pid:[4026531836]' | '') ;;", script );
        Assert.Contains( "*) sm_nodes=-m:1 ;;", script );
    }

    [Fact]
    public void EachReleaseArchitectureHasItsDotnetRuntime( )
    {
        Assert.Equal( "linux-x64", NativePublish.RuntimeOf( "x86_64" ) );
        Assert.Equal( "linux-arm64", NativePublish.RuntimeOf( "aarch64" ) );
        Assert.Throws<ArgumentException>( ( ) => NativePublish.RuntimeOf( "riscv64" ) );
    }

    /// <summary>Each <c>dotnet publish</c> command of the script, its continuation lines joined, with the project, runtime and output named.</summary>
    private static List<string[]> Publishes( string script )
    {
        var commands = script
            .Replace( "\\\n", " ", StringComparison.Ordinal )
            .Split( '\n' )
            .Select( line => line.Trim( ) )
            .Where( line => line.StartsWith( "dotnet publish ", StringComparison.Ordinal ) );

        return commands
            .Select( Arguments )
            .ToList( );
    }

    /// <summary>The arguments after <c>dotnet</c>, with the script's variables replaced by what they name.</summary>
    private static string[] Arguments( string command ) => command
        .Split( ' ', StringSplitOptions.RemoveEmptyEntries )
        .Skip( 1 )
        .SelectMany( Expand )
        .ToArray( );

    private static IEnumerable<string> Expand( string token ) => token switch
    {
        "\"$project_path\"" or "\"$script_dir/src/Wayscriber.Configurator/Wayscriber.Configurator.csproj\"" => [Project],
        "\"$runtime_id\"" => [Runtime],
        "\"$publish_dir\"" or "\"$companion_dir\"" => [Output],
        "$sm_nodes" => MsBuildNodes.Arguments,
        _ => [token]
    };
}
