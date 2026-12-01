using System.Text.Json;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>
/// The later switch to Wayscriber 1.0.0 is a change of <c>packaging/identity.json</c> alone: the identity may carry the release version,
/// the recipes take it from there, and the build embeds that version and the identity's release page in the executables.
/// </summary>
[Trait( "Category", "Linux" )]
public sealed class IdentitySwitchTests
{
    private const string WayscriberReleases = "https://github.com/devmobasa/wayscriber/releases";

    /// <summary>This project's own release page, which every build before 1.0.0 reads.</summary>
    private const string OwnReleases = "https://github.com/devmobasa/sharpmarker-next/releases";

    // MSBuild prints a single property bare and several as JSON, so the version is asked for with the property it comes from.
    private static readonly string[] Versions = ["-getProperty:Version", "-getProperty:SharpMarkerProductVersion"];

    [Fact]
    public async Task AnIdentityThatCarriesAVersionReleasesThatVersion( )
    {
        using var folder = new Workspace( );
        var identity = WriteWayscriberAtOneZero( folder );
        var output = Path.Combine( folder.Root, "aur" );

        var printed = await ToolCliTests.Run( "package", "identity", "--identity", identity );
        var rendered = await ToolCliTests.Run( "package", "aur", "--identity", identity, "--output", output );

        Assert.True( printed.ExitCode == 0, printed.Error );
        Assert.Contains( "package=wayscriber\n", printed.Output );
        Assert.Contains( "\nversion=1.0.0\n", printed.Output );
        Assert.True( rendered.ExitCode == 0, rendered.Error );
        Assert.Contains( "pkgname=wayscriber-bin\n_package=wayscriber\npkgver=1.0.0\n", File.ReadAllText( Path.Combine( output, "PKGBUILD" ) ) );
    }

    [Fact]
    public async Task TheBuildEmbedsTheIdentitysVersionAndReleasePage( )
    {
        using var folder = new Workspace( );
        var identity = WriteWayscriberAtOneZero( folder );

        var app = await Evaluate( "src/SharpMarker.App/SharpMarker.App.csproj", identity, Versions );
        var configurator = await Evaluate( "src/SharpMarker.Configurator/SharpMarker.Configurator.csproj", identity, Versions );
        var services = await Evaluate( "src/SharpMarker.Services/SharpMarker.Services.csproj", identity, "-getItem:AssemblyMetadata" );

        Assert.Equal( "1.0.0", Property( app, "Version" ) );
        Assert.Equal( "1.0.0", Property( configurator, "Version" ) );
        Assert.Contains( ("SharpMarker.ReleasesPage", WayscriberReleases), Metadata( services ) );
    }

    [Fact]
    public async Task WithoutAVersionTheIdentityKeepsTheProductVersionAndNamesItsOwnReleasePage( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber with { Releases = OwnReleases } );

        var services = await Evaluate( "src/SharpMarker.Services/SharpMarker.Services.csproj", identity, "-getItem:AssemblyMetadata" );
        var app = await Evaluate( "src/SharpMarker.App/SharpMarker.App.csproj", identity, Versions );

        Assert.Equal( PackageIdentity.ProductVersion( Workspace.Repository ), Property( app, "Version" ) );
        Assert.Contains( ("SharpMarker.ReleasesPage", OwnReleases), Metadata( services ) );
    }

    /// <summary>Wayscriber's identity with the version 1.0.0 in the file, as the switch will write it.</summary>
    private static string WriteWayscriberAtOneZero( Workspace folder )
    {
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber ) );

        return folder.Write( "wayscriber.json", text.Replace( "{", "{\"version\":\"1.0.0\",", StringComparison.Ordinal ) );
    }

    /// <summary>Evaluates a project as the build would, with the identity file given or the committed one, and returns MSBuild's JSON.</summary>
    private static async Task<JsonDocument> Evaluate( string project, string? identity, params string[] queries )
    {
        List<string> arguments = ["msbuild", Path.Combine( Workspace.Repository, project ), .. queries, "-nodeReuse:false", "-p:Configuration=Release"];
        if ( identity is not null )
        {
            arguments.Add( "-p:SharpMarkerIdentityFile=" + identity );
        }

        var result = await ToolProcess.Run( ToolProcess.Dotnet, arguments, Workspace.Repository, timeout: TimeSpan.FromSeconds( 120 ),
            cancellation: TestContext.Current.CancellationToken );

        Assert.True( result.ExitCode == 0, result.Output + result.Error );

        return JsonDocument.Parse( result.Output );
    }

    private static string? Property( JsonDocument document, string name ) => document.RootElement
        .GetProperty( "Properties" )
        .GetProperty( name )
        .GetString( );

    private static IReadOnlyList<(string Key, string? Value)> Metadata( JsonDocument document )
    {
        var items = document.RootElement
            .GetProperty( "Items" )
            .GetProperty( "AssemblyMetadata" );

        return items
            .EnumerateArray( )
            .Select( item => (item.GetProperty( "Identity" ).GetString( )!, item.GetProperty( "Value" ).GetString( )) )
            .ToArray( );
    }
}
