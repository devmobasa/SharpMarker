using System.Text.Json;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class PackageIdentityTests
{
    [Fact]
    public void TheCommittedIdentityIsWayscribersAndPairsItsVersionWithItsReleasePage( )
    {
        var identity = PackagingFixtures.Default;

        Assert.Equal( "wayscriber", identity.Package );
        Assert.Equal( "wayscriber", identity.Binary );
        Assert.Equal( "wayscriber-configurator", identity.ConfiguratorBinary );
        Assert.Equal( "wayscriber", identity.AppId );
        Assert.Equal( "wayscriber.service", identity.Service );
        Assert.Equal( "wayscriber.desktop", identity.DesktopFile );
        Assert.Equal( "wayscriber", identity.Icon );
        Assert.Equal( "Wayscriber", identity.DisplayName );
        Assert.Equal( "https://wayscriber.com", identity.Homepage );
        Assert.True( identity.IsWayscriber );
        Assert.Empty( identity.Problems( ) );
        Assert.Empty( identity.FeedProblems( identity.ReleaseVersion( Workspace.Repository ) ) );
    }

    // Before 1.0.0 the identity reads this project's own release page; 1.0.0 and the Wayscriber page arrive in the same change.
    [Theory]
    [InlineData( "0.1.0", "https://github.com/devmobasa/sharpmarker-next/releases", true )]
    [InlineData( "1.0.0", "https://github.com/devmobasa/wayscriber/releases", true )]
    [InlineData( "2.3.4", "https://github.com/devmobasa/wayscriber/releases", true )]
    [InlineData( "0.9.9", "https://github.com/devmobasa/wayscriber/releases", false )]
    [InlineData( "1.0.0", "https://github.com/devmobasa/sharpmarker-next/releases", false )]
    public void TheVersionAndTheReleasePageSwitchTogether( string version, string releases, bool paired )
    {
        var identity = PackagingFixtures.Wayscriber with { Releases = releases, Version = version };

        Assert.Equal( paired, !identity.FeedProblems( version ).Any( ) );
    }

    [Fact]
    public void AnotherIdentityNeverReadsWayscribersReleasePage( )
    {
        var identity = PackagingFixtures.SharpMarker with { Releases = PackageIdentity.WayscriberReleases };

        Assert.Equal( ["sharpmarker 1.0.0 may not read https://github.com/devmobasa/wayscriber/releases, which offers Wayscriber 0.9 to every build " +
                       "before 1.0.0"], identity.FeedProblems( "1.0.0" ) );
    }

    [Fact]
    public void AnIdentityRoundTripsThroughItsFile( )
    {
        using var folder = new Workspace( );

        Assert.Equal( PackagingFixtures.Wayscriber, PackageIdentity.Load( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber ) ) );
    }

    [Fact]
    public void AnUnknownOrMissingNameIsRefused( )
    {
        using var folder = new Workspace( );
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default ) );
        var unknown = folder.Write( "unknown.json", text.Replace( "{", "{\"channel\":\"stable\",", StringComparison.Ordinal ) );
        var missing = folder.Write( "missing.json", text.Replace( "\"maintainer\"", "\"owner\"", StringComparison.Ordinal ) );

        Assert.Throws<JsonException>( ( ) => PackageIdentity.Load( unknown ) );
        Assert.Throws<JsonException>( ( ) => PackageIdentity.Load( missing ) );
    }

    // The build reads the version and the release page as plain text, so a JSON escape would mean one thing to it and another here.
    [Theory]
    [InlineData( "{", "{\"version\":\"1.0.\\u0030\"," )]
    [InlineData( PackageIdentity.WayscriberReleases, "https:\\/\\/github.com/devmobasa/wayscriber/releases" )]
    public void AJsonEscapeTheBuildWouldReadLiterallyIsRefused( string original, string escaped )
    {
        using var folder = new Workspace( );
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Wayscriber ) );
        var path = folder.Write( "escaped.json", text.Replace( original, escaped, StringComparison.Ordinal ) );

        var error = Assert.Throws<InvalidDataException>( ( ) => PackageIdentity.Load( path ) );

        Assert.Contains( "backslash", error.Message );
    }

    [Fact]
    public void ANameTheFileGivesTwiceIsRefused( )
    {
        using var folder = new Workspace( );
        var text = File.ReadAllText( PackagingFixtures.WriteIdentity( folder, PackagingFixtures.Default ) );
        var path = folder.Write( "twice.json", text.Replace( "{", "{\"version\":\"1.0.0\",\"version\":\"2.0.0\",", StringComparison.Ordinal ) );

        Assert.Throws<JsonException>( ( ) => PackageIdentity.Load( path ) );
    }

    public static TheoryData<PackageIdentity, string> Borrowed => new( )
    {
        {
            PackagingFixtures.SharpMarker with { Binary = "wayscriber" },
            "Binary belongs to the Rust Wayscriber packages unless the package itself is wayscriber: wayscriber"
        },
        {
            PackagingFixtures.SharpMarker with { ConfiguratorBinary = "wayscriber-configurator" },
            "ConfiguratorBinary belongs to the Rust Wayscriber packages unless the package itself is wayscriber: wayscriber-configurator"
        },
        {
            PackagingFixtures.SharpMarker with { Service = "wayscriber.service" },
            "Service belongs to the Rust Wayscriber packages unless the package itself is wayscriber: wayscriber.service"
        }
    };

    [Theory]
    [MemberData( nameof( Borrowed ) )]
    public void ANonWayscriberIdentityCannotBorrowAWayscriberName( PackageIdentity identity, string problem )
    {
        Assert.Contains( problem, identity.Problems( ) );
    }

    [Fact]
    public void WayscribersOwnIdentityMayUseItsNames( )
    {
        Assert.True( PackagingFixtures.Wayscriber.IsWayscriber );
        Assert.Empty( PackagingFixtures.Wayscriber.Problems( ) );
    }

    [Fact]
    public void NamesQuotesAndAddressesAreChecked( )
    {
        var identity = PackagingFixtures.SharpMarker with
        {
            Package = "Sharp Marker",
            DesktopFile = "sharpmarker",
            Description = "It's here",
            Homepage = "http://example.org/"
        };

        string[] expected =
        [
            "Package must be a lower-case package name: Sharp Marker",
            "DesktopFile must be a plain file name ending in .desktop: sharpmarker",
            "Description must be one line without quotes, $, ` or \\: It's here",
            "Homepage must be an https URL without a trailing slash: http://example.org/"
        ];

        Assert.Equal( expected, identity.Problems( ) );
    }

    [Fact]
    public void AnIdentitysVersionIsMajorMinorPatchAndOverridesTheProductVersion( )
    {
        using var folder = new Workspace( );
        var properties = "<Project><PropertyGroup><SharpMarkerProductVersion>1.2.3</SharpMarkerProductVersion></PropertyGroup></Project>";
        folder.Write( "Directory.Build.props", properties );

        Assert.Equal( "1.0.0", (PackagingFixtures.Wayscriber with { Version = "1.0.0" }).ReleaseVersion( folder.Root ) );
        Assert.Equal( "1.2.3", PackagingFixtures.Wayscriber.ReleaseVersion( folder.Root ) );
        Assert.Contains( "Version must be MAJOR.MINOR.PATCH: 1.0", (PackagingFixtures.Default with { Version = "1.0" }).Problems( ) );
    }

    [Fact]
    public void TheVersionIsTheProductVersionBothExecutablesReport( )
    {
        using var folder = new Workspace( );
        var properties = "<Project><PropertyGroup><SharpMarkerProductVersion>1.2.3</SharpMarkerProductVersion></PropertyGroup></Project>";
        folder.Write( "Directory.Build.props", properties );

        Assert.Equal( "1.2.3", PackageIdentity.ProductVersion( folder.Root ) );
    }

    [Theory]
    [InlineData( "1.0" )]
    [InlineData( "1.0.0-rc.1" )]
    [InlineData( "v1.0.0" )]
    [InlineData( "1.0.0+abc" )]
    public void AReleaseVersionIsMajorMinorPatch( string version )
    {
        Assert.Throws<ArgumentException>( ( ) => PackageIdentity.RequireVersion( version ) );
    }
}
