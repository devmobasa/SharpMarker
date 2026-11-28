using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using SharpMarker.Config;

namespace SharpMarker.Architecture.Tests;

/// <summary>The overlay and its companion are one product: they report one version from one MSBuild property.</summary>
public sealed class ProductVersionTests
{
    [Fact]
    public void TheOverlayAndTheConfiguratorEmbedTheSameVersionAndSourceRevision( )
    {
        var app = Informational( "SharpMarker.App" );
        var configurator = Informational( "SharpMarker.Configurator" );

        Assert.Equal( app, configurator );
        Assert.Equal( Assembly
            .Load( "SharpMarker.App" )
            .GetName( )
            .Version, Assembly
            .Load( "SharpMarker.Configurator" )
            .GetName( )
            .Version );

        var build = BuildInfo.Parse( app );
        Assert.Equal( SharedProductVersion( ), build.Version );
        Assert.NotNull( build.Revision );
    }

    [Theory]
    [InlineData( "src/SharpMarker.App/SharpMarker.App.csproj" )]
    [InlineData( "src/SharpMarker.Configurator/SharpMarker.Configurator.csproj" )]
    public void EachExecutableTakesItsVersionFromTheSharedProperty( string project )
    {
        var versions = XDocument
            .Load( Path.Combine( FindRoot( ), project ) )
            .Descendants( "Version" )
            .Select( element => element.Value )
            .ToArray( );

        Assert.Equal( ["$(SharpMarkerProductVersion)"], versions );
    }

    private static string? Informational( string assembly ) =>
        Assembly
            .Load( assembly )
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>( )?.InformationalVersion;

    /// <summary>The release identity's version when it carries one, else the default in Directory.Build.props.</summary>
    private static string SharedProductVersion( )
    {
        using var identity = JsonDocument.Parse( File.ReadAllText( Path.Combine( FindRoot( ), "packaging/identity.json" ) ) );
        if ( identity.RootElement.TryGetProperty( "version", out var version ) )
        {
            return version.GetString( )!;
        }

        return XDocument
            .Load( Path.Combine( FindRoot( ), "Directory.Build.props" ) )
            .Descendants( "SharpMarkerProductVersion" )
            .Single( element => element.Attribute( "Condition" ) is null && element.Parent?.Attribute( "Condition" ) is null )
            .Value;
    }

    private static string FindRoot( )
    {
        for ( var current = new DirectoryInfo( AppContext.BaseDirectory ); current is not null; current = current.Parent )
        {
            if ( File.Exists( Path.Combine( current.FullName, "SharpMarker.slnx" ) ) )
            {
                return current.FullName;
            }
        }

        throw new DirectoryNotFoundException( "Run architecture checks in the repository checkout." );
    }
}
