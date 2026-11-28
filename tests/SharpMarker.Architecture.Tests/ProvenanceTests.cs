using System.Text.Json;
using System.Xml.Linq;

namespace SharpMarker.Architecture.Tests;

public sealed class ProvenanceTests
{
    [Fact]
    public void DistributedIconsCarryTheirUpstreamMitNotice( )
    {
        var notice = File.ReadAllText( Path.Combine( AppContext.BaseDirectory, "licenses", "Wayscriber-MIT.txt" ) );
        Assert.Contains( "Copyright (c) 2025", notice, StringComparison.Ordinal );
        Assert.Contains( "Permission is hereby granted", notice, StringComparison.Ordinal );
        Assert.Contains( "THE SOFTWARE IS PROVIDED", notice, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "App" )]
    [InlineData( "Configurator" )]
    public void EachExecutableShipsTheCompleteNoticeBundle( string project )
    {
        var root = ProjectModel.RepositoryRoot( );
        var output = BuildOutput( root, project );
        Assert.Equal( File.ReadAllBytes( Path.Combine( root, LocalNames.Index ) ), File.ReadAllBytes( Path.Combine( output, LocalNames.Index ) ) );
        Assert.Equal( File.ReadAllBytes( Path.Combine( root, LocalNames.License ) ), File.ReadAllBytes( Path.Combine( output, LocalNames.License ) ) );

        var licenses = Directory.GetFiles( Path.Combine( root, LocalNames.Licenses ), LocalNames.TextPattern );
        Assert.NotEmpty( licenses );
        foreach ( var source in licenses )
        {
            var shipped = Path.Combine( output, LocalNames.Licenses, Path.GetFileName( source ) );
            Assert.True( File.Exists( shipped ), $"{project} is missing {shipped}." );

            var original = File.ReadAllBytes( source );
            Assert.NotEmpty( original );
            Assert.Equal( original, File.ReadAllBytes( shipped ) );
        }
    }

    [Fact]
    public void EveryShippedPackageHasAVersionedNoticeAndLicenseText( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var index = File.ReadAllText( Path.Combine( root, LocalNames.Index ) );

        foreach ( var project in Directory.EnumerateFiles( Path.Combine( root, LocalNames.Source ), LocalNames.ProjectPattern, SearchOption.AllDirectories ) )
        {
            foreach ( var reference in XDocument.Load( project ).Descendants( LocalNames.PackageReference ) )
            {
                var name = reference.Attribute( LocalNames.Include )?.Value;
                Assert.False( string.IsNullOrEmpty( name ), $"{project} has an unnamed package reference." );
                Assert.Contains( $"| {name} |", index, StringComparison.Ordinal );
            }
        }

        foreach ( var project in new[] { "App", "Configurator" } )
        {
            AssertResolvedPackageNotices( root, project, index );
        }

        AssertLicenseLinksExist( root, index );
    }

    private static void AssertResolvedPackageNotices( string root, string project, string index )
    {
        var assets = Path.Combine( ProjectModel.ProjectDirectory( root, project ), LocalNames.Intermediate, LocalNames.Assets );
        using var document = JsonDocument.Parse( File.ReadAllText( assets ) );
        foreach ( var target in document.RootElement.GetProperty( LocalNames.Targets ).EnumerateObject( ) )
        {
            foreach ( var package in target.Value.EnumerateObject( ) )
            {
                if ( IsShippedPackage( package.Value ) )
                {
                    var identity = package.Name.Split( '/' );
                    var prefix = $"| {identity[0]} | {identity[1]} |";
                    var row = Assert.Single( index.Split( '\n' ), line => line.StartsWith( prefix, StringComparison.Ordinal ) );
                    Assert.Contains( LocalNames.LicenseLink, row, StringComparison.Ordinal );
                }
            }
        }
    }

    private static bool IsShippedPackage( JsonElement item )
    {
        if ( item.GetProperty( LocalNames.Type ).GetString( ) != LocalNames.Package )
        {
            return false;
        }

        return HasRuntimeAssets( item, LocalNames.Runtime ) || HasRuntimeAssets( item, LocalNames.Native ) || HasLinuxRuntimeAssets( item );
    }

    private static bool HasRuntimeAssets( JsonElement item, string kind )
    {
        if ( !item.TryGetProperty( kind, out var assets ) )
        {
            return false;
        }

        return assets
            .EnumerateObject( )
            .Any( asset => !asset.Name.EndsWith( LocalNames.Placeholder, StringComparison.Ordinal ) );
    }

    private static bool HasLinuxRuntimeAssets( JsonElement item )
    {
        if ( !item.TryGetProperty( LocalNames.RuntimeTargets, out var assets ) )
        {
            return false;
        }

        return assets
            .EnumerateObject( )
            .Any( asset => asset.Name.StartsWith( LocalNames.LinuxRuntime, StringComparison.Ordinal ) );
    }

    private static void AssertLicenseLinksExist( string root, string index )
    {
        foreach ( var source in Directory.GetFiles( Path.Combine( root, LocalNames.Licenses ), LocalNames.TextPattern ) )
        {
            Assert.Contains( LocalNames.LicenseLink + Path.GetFileName( source ) + ")", index, StringComparison.Ordinal );
        }

        foreach ( var link in index.Split( LocalNames.LicenseLink, StringSplitOptions.None ).Skip( 1 ) )
        {
            var end = link.IndexOf( ')' );
            Assert.True( end > 0, "A license link is incomplete." );

            var path = Path.Combine( root, LocalNames.Licenses, link[..end] );
            Assert.True( File.Exists( path ), $"The notice index links to a missing license: {path}." );
        }
    }

    private static string BuildOutput( string root, string project ) =>
        Path.Combine( ProjectModel.ProjectDirectory( root, project ), LocalNames.Binary, ProjectModel.Configuration, LocalNames.Framework );

    private static class LocalNames
    {
        public const string Index = "THIRD-PARTY-NOTICES.md";

        public const string License = "LICENSE";

        public const string Licenses = "licenses";

        public const string TextPattern = "*.txt";

        public const string Source = "src";

        public const string ProjectPattern = "*.csproj";

        public const string PackageReference = "PackageReference";

        public const string Include = "Include";

        public const string Intermediate = "obj";

        public const string Assets = "project.assets.json";

        public const string Targets = "targets";

        public const string Type = "type";

        public const string Package = "package";

        public const string Runtime = "runtime";

        public const string Native = "native";

        public const string RuntimeTargets = "runtimeTargets";

        public const string Placeholder = "/_._";

        public const string LinuxRuntime = "runtimes/linux-";

        public const string LicenseLink = "](licenses/";

        public const string Binary = "bin";

        public const string Framework = "net11.0";
    }
}
