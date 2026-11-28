using System.Xml.Linq;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>
/// The Mac release's signing decisions, which hold on any host: which options sign how, the inside-out order and arguments of a
/// Developer ID signature, notarytool's arguments and verdict, the archive's name and the entitlements the executables take.
/// </summary>
public sealed class MacSigningTests
{
    private const string Identity = "Developer ID Application: Example (TEAM123456)";

    private static readonly string App = Path.Combine( "/out", "Wayscriber.app" );

    private static readonly string Code = Path.Combine( App, "Contents", "MacOS" );

    private static readonly string Entitlements = Path.Combine( "/repo", "packaging", "macos", "Wayscriber.entitlements" );

    [Fact]
    public void WithoutAnIdentityTheBuildIsSignedAdHocAndItsArchiveIsNamedUnsigned( )
    {
        var signing = MacSigning.From( Options( ) );

        Assert.Same( MacSigning.AdHoc, signing );
        Assert.False( signing.IsNotarized );
        Assert.Equal( "Wayscriber-v1.0.0-macos-arm64-unsigned.zip", ReleaseAssets.MacArchive( "1.0.0", signing.IsNotarized ) );
    }

    [Fact]
    public void ADeveloperIdBuildIsNotarizedAndItsArchiveCarriesThePlainName( )
    {
        var signing = MacSigning.From( Options( "--sign", Identity, "--keychain", "/tmp/release.keychain-db", "--notary-key", "/tmp/key.p8",
            "--notary-key-id", "KEY1234567", "--notary-issuer", "00000000-0000-0000-0000-000000000000" ) );

        Assert.True( signing.IsNotarized );
        Assert.Equal( new MacNotary( "/tmp/key.p8", "KEY1234567", "00000000-0000-0000-0000-000000000000" ), signing.Notary );
        Assert.Equal( "Wayscriber-v1.0.0-macos-arm64.zip", ReleaseAssets.MacArchive( "1.0.0", signing.IsNotarized ) );
    }

    [Theory]
    [InlineData( "--sign", Identity )]
    [InlineData( "--sign", Identity, "--notary-key", "/tmp/key.p8", "--notary-key-id", "KEY1234567" )]
    [InlineData( "--keychain", "/tmp/release.keychain-db" )]
    [InlineData( "--notary-key", "/tmp/key.p8", "--notary-key-id", "KEY1234567", "--notary-issuer", "issuer" )]
    public void ADeveloperIdSignatureNeedsTheWholeNotarySetAndNothingElseImpliesOne( params string[] arguments )
    {
        Assert.Throws<ArgumentException>( ( ) => MacSigning.From( Options( arguments ) ) );
    }

    [Fact]
    public void TheBundleIsSignedInsideOutWithTheHardenedRuntimeAndATimestamp( )
    {
        var signing = new MacSigning( Identity, "/tmp/release.keychain-db", new MacNotary( "/tmp/key.p8", "KEY1234567", "issuer" ) );
        var companion = Path.Combine( Code, "companion" );
        MacCode[] nested =
        [
            new( Path.Combine( Code, "libSkiaSharp.dylib" ), false ),
            new( Path.Combine( companion, "wayscriber-configurator" ), true ),
            new( Path.Combine( companion, "libAvaloniaNative.dylib" ), false )
        ];

        var plan = signing.Plan( App, nested, Entitlements );

        string[] common = ["--force", "--timestamp", "--options", "runtime", "--sign", Identity, "--keychain", "/tmp/release.keychain-db"];
        string[][] expected =
        [
            [.. common, Path.Combine( companion, "libAvaloniaNative.dylib" )],
            [.. common, "--entitlements", Entitlements, Path.Combine( companion, "wayscriber-configurator" )],
            [.. common, Path.Combine( Code, "libSkiaSharp.dylib" )],
            [.. common, "--entitlements", Entitlements, App]
        ];
        Assert.Equal( expected, plan );
    }

    [Fact]
    public void AnAdHocBuildHasNoDeveloperIdPlan( )
    {
        Assert.Throws<InvalidOperationException>( ( ) => MacSigning.AdHoc.Plan( App, [], Entitlements ) );
    }

    [Fact]
    public void NotarizationWaitsForApplesVerdictAndReadsItsLogWithTheSameKey( )
    {
        var signing = new MacSigning( Identity, null, new MacNotary( "/tmp/key.p8", "KEY1234567", "issuer" ) );
        string[] credentials = ["--key", "/tmp/key.p8", "--key-id", "KEY1234567", "--issuer", "issuer"];

        Assert.Equal( ["notarytool", "submit", "/out/notarization.zip", .. credentials, "--wait", "--output-format", "json"],
            signing.Submit( "/out/notarization.zip" ) );
        Assert.Equal( ["notarytool", "log", "abc-123", .. credentials], signing.Log( "abc-123" ) );
        Assert.Equal( ("abc-123", "Accepted"), MacSigning.Verdict( "{\"id\":\"abc-123\",\"message\":\"Processing complete\",\"status\":\"Accepted\"}" ) );
        Assert.Equal( ("abc-124", "Invalid"), MacSigning.Verdict( "{\"id\":\"abc-124\",\"message\":\"Processing complete\",\"status\":\"Invalid\"}" ) );
        Assert.Equal( ("", ""), MacSigning.Verdict( "Error: HTTP status code: 401. Unable to authenticate." ) );
        Assert.Equal( ("", ""), MacSigning.Verdict( "[]" ) );
    }

    [Theory]
    [InlineData( "CFFAEDFE0C0000010000000002000000", true )]
    [InlineData( "CFFAEDFE0C0000010000000006000000", false )]
    [InlineData( "FEEDFACF0100000C0000000000000002", true )]
    [InlineData( "CAFEBABE000000010100000C0000000000000020000000100000000000000000CFFAEDFE0C0000010000000002000000", true )]
    [InlineData( "4D5A9000030000000400000000000000", false )]
    public void OnlyMachOExecutablesTakeTheEntitlements( string header, bool executable )
    {
        using var folder = new TemporaryDirectory( );
        var path = Path.Combine( folder.Root, "code" );
        File.WriteAllBytes( path, Convert.FromHexString( header ) );

        Assert.Equal( executable, MacSigning.IsExecutable( path ) );
    }

    [Fact]
    public void TheExecutablesMayRunJitCompiledCodeAndNothingElseIsRelaxed( )
    {
        var plist = XDocument.Load( Path.Combine( Workspace.Repository, MacSigning.EntitlementsPath ) );
        var entries = plist.Root!.Element( "dict" )!.Elements( ).ToArray( );

        Assert.Equal( ["key", "true"], entries.Select( entry => entry.Name.LocalName ) );
        Assert.Equal( "com.apple.security.cs.allow-jit", entries[0].Value );
    }

    private static CommandArguments Options( params string[] arguments ) =>
        CliCommands.Options( CliCommands.Parse( "mac-preview", "build" ), ["--root", "/repo", "--output", "/out", .. arguments] );
}
