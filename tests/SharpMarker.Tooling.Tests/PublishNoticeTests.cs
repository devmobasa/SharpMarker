using System.Reflection;
using System.Text.Json;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class PublishNoticeTests
{
    [Theory]
    [InlineData( "App" )]
    [InlineData( "Configurator" )]
    public async Task PublishIncludesEveryNoticeAndNotTheNoticeProps( string project )
    {
        var configuration = typeof( PublishNoticeTests ).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>( )!.Configuration;
        var projectName = LocalNames.ProjectPrefix + project;
        var path = Path.Combine( Workspace.Repository, LocalNames.Source, projectName, projectName + LocalNames.ProjectExtension );
        var result = await ToolProcess.Run( ToolProcess.Dotnet,
            ["msbuild", path, "-t:ComputeResolvedFilesToPublishList", "-getItem:ResolvedFileToPublish", "-p:Configuration=" + configuration,
                "-nodeReuse:false", .. MsBuildNodes.Arguments],
            Workspace.Repository, cancellation: TestContext.Current.CancellationToken );
        Assert.True( result.ExitCode == 0, result.Output + result.Error );

        using var document = JsonDocument.Parse( result.Output );
        var items = document.RootElement.GetProperty( "Items" ).GetProperty( "ResolvedFileToPublish" );
        var paths = items
            .EnumerateArray( )
            .Select( item => item.GetProperty( "RelativePath" ).GetString( ) )
            .ToHashSet( StringComparer.Ordinal );
        Assert.Contains( "LICENSE", paths );
        Assert.Contains( "THIRD-PARTY-NOTICES.md", paths );

        var licenses = Directory.GetFiles( Path.Combine( Workspace.Repository, LocalNames.Licenses ), LocalNames.TextPattern );
        Assert.NotEmpty( licenses );
        foreach ( var license in licenses )
        {
            Assert.Contains( LocalNames.Licenses + "/" + Path.GetFileName( license ), paths );
        }

        Assert.DoesNotContain( "licenses/Notices.props", paths );
        Assert.DoesNotContain( "Notices.props", paths );
    }

    private static class LocalNames
    {
        public const string Source = "src";

        public const string ProjectPrefix = "SharpMarker.";

        public const string ProjectExtension = ".csproj";

        public const string Licenses = "licenses";

        public const string TextPattern = "*.txt";
    }
}
