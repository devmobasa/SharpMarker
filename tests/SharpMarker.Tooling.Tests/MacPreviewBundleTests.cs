using System.Diagnostics;
using System.Reflection;
using System.Runtime.Versioning;
using System.Xml.Linq;
using SharpMarker.Config;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class MacPreviewBundleTests
{
    [Fact]
    public void ScreenRecordingUsageIsPackagedInBothLanguages( )
    {
        using var folder = new TemporaryDirectory( );
        MacPreviewBundle.WritePermissionStrings( folder.Root );

        var english = XDocument.Load( Path.Combine( folder.Root, "en.lproj", "InfoPlist.strings" ) );
        var chinese = XDocument.Load( Path.Combine( folder.Root, "zh-Hans.lproj", "InfoPlist.strings" ) );

        Assert.Contains( "on this Mac", english.Descendants( "string" ).Single( ).Value, StringComparison.Ordinal );
        Assert.Contains( "在这台 Mac 上", chinese.Descendants( "string" ).Single( ).Value, StringComparison.Ordinal );
    }

    [Fact]
    public void BundleExplainsExplicitScreenCaptureWithoutRequestingUnrelatedPermissions( )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        var path = Path.Combine( folder.Root, "Info.plist" );
        MacPreviewBundle.WriteManifest( path, folder.Root );
        var manifest = XDocument.Load( path );
        var key = Assert.Single( manifest.Descendants( "key" ), item => item.Value == "NSScreenCaptureUsageDescription" );
        Assert.Contains( "screenshot", Assert.IsType<XElement>( key.NextNode ).Value, StringComparison.OrdinalIgnoreCase );
        Assert.Contains( "recording", Assert.IsType<XElement>( key.NextNode ).Value, StringComparison.OrdinalIgnoreCase );
        Assert.DoesNotContain( manifest.Descendants( "key" ), item => item.Value is "NSMicrophoneUsageDescription" or "NSCameraUsageDescription" );
    }

    [Fact]
    public void BundleNamesTheAppWayscriberAndNeverAPreview( )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        var path = Path.Combine( folder.Root, "Info.plist" );

        MacPreviewBundle.WriteManifest( path, folder.Root );

        var manifest = XDocument.Load( path );
        foreach ( var name in new[] { "CFBundleName", "CFBundleDisplayName" } )
        {
            var key = Assert.Single( manifest.Descendants( "key" ), item => item.Value == name );
            Assert.Equal( "Wayscriber", Assert.IsType<XElement>( key.NextNode ).Value );
        }

        var shown = manifest.Descendants( "key" ).Where( key => key.Value.EndsWith( "Name", StringComparison.Ordinal ) ||
                                                                key.Value.EndsWith( "Description", StringComparison.Ordinal ) );
        Assert.All( shown, key => Assert.DoesNotContain( "preview", Assert.IsType<XElement>( key.NextNode ).Value, StringComparison.OrdinalIgnoreCase ) );
    }

    [Fact]
    public void BundleIdentifiesTheAppAsCsWayscriberMacAndStartsTheWayscriberExecutable( )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        var path = Path.Combine( folder.Root, "Info.plist" );

        MacPreviewBundle.WriteManifest( path, folder.Root );

        var manifest = XDocument.Load( path );
        var identifier = Assert.Single( manifest.Descendants( "key" ), item => item.Value == "CFBundleIdentifier" );
        var executable = Assert.Single( manifest.Descendants( "key" ), item => item.Value == "CFBundleExecutable" );
        Assert.Equal( "cs.wayscriber.mac", Assert.IsType<XElement>( identifier.NextNode ).Value );
        Assert.Equal( "Wayscriber", Assert.IsType<XElement>( executable.NextNode ).Value );
    }

    [Fact]
    public void BundleNamesItsAppIconSoMacOsNeverShowsThePlaceholder( )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        var path = Path.Combine( folder.Root, "Info.plist" );

        MacPreviewBundle.WriteManifest( path, folder.Root );

        var manifest = XDocument.Load( path );
        var icon = Assert.Single( manifest.Descendants( "key" ), item => item.Value == "CFBundleIconFile" );
        Assert.Equal( "AppIcon.icns", Assert.IsType<XElement>( icon.NextNode ).Value );
    }

    [Fact]
    public void RepositoryShipsAMacAppIconWithEverySizeFromSixteenToRetinaFiveTwelve( )
    {
        var path = Path.Combine( Workspace.Repository, "packaging/icons/application.icns" );

        var chunks = MacIconChunks.Read( File.ReadAllBytes( path ) );

        // ic04 and ic11 are 16 pt, ic05 and ic12 32 pt, ic07 and ic13 128 pt, ic08 and ic14 256 pt, ic09 and ic10 512 pt (@1x, @2x).
        Assert.Superset( new HashSet<string>( StringComparer.Ordinal ) { "ic04", "ic11", "ic05", "ic12", "ic07", "ic13", "ic08", "ic14", "ic09", "ic10" },
            new HashSet<string>( chunks, StringComparer.Ordinal ) );
    }

    [Fact]
    public void BundleExportsTheEditableShapePasteboardTypeWithItsExistingMimeTag( )
    {
        using var folder = new TemporaryDirectory( );
        File.WriteAllText( Path.Combine( folder.Root, "Directory.Build.props" ),
            "<Project><PropertyGroup><SharpMarkerProductVersion>0.1.0</SharpMarkerProductVersion></PropertyGroup></Project>" );
        var path = Path.Combine( folder.Root, "Info.plist" );

        MacPreviewBundle.WriteManifest( path, folder.Root );

        var manifest = XDocument.Load( path );

        var exportedKey = Assert.Single( manifest.Descendants( "key" ), key => key.Value == "UTExportedTypeDeclarations" );
        var declarations = Assert.IsType<XElement>( exportedKey.NextNode );
        Assert.Equal( "array", declarations.Name.LocalName );

        var declaration = Assert.Single( declarations.Elements( "dict" ) );
        var identifier = Assert.Single( declaration.Elements( "key" ), key => key.Value == "UTTypeIdentifier" );
        Assert.Equal( "cs.wayscriber.shapes", Assert.IsType<XElement>( identifier.NextNode ).Value );

        var conformance = Assert.Single( declaration.Elements( "key" ), key => key.Value == "UTTypeConformsTo" );
        var conformsTo = Assert.IsType<XElement>( conformance.NextNode );
        Assert.Equal( "array", conformsTo.Name.LocalName );
        Assert.Equal( "public.json", Assert.Single( conformsTo.Elements( "string" ) ).Value );

        var tags = Assert.Single( declaration.Elements( "key" ), key => key.Value == "UTTypeTagSpecification" );
        var tagDictionary = Assert.IsType<XElement>( tags.NextNode );
        Assert.Equal( "dict", tagDictionary.Name.LocalName );
        var mime = Assert.Single( tagDictionary.Elements( "key" ), key => key.Value == "public.mime-type" );
        Assert.Equal( "application/x-wayscriber-shapes", Assert.IsType<XElement>( mime.NextNode ).Value );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( "--version" )]
    [InlineData( "-V" )]
    public async Task ExtractedAppChecksBothVersionFlagsThroughACommandLink( string? wrongFlag )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            Assert.Skip( "This fixture uses executable shell scripts and a Unix command link." );

            return;
        }

        const string version = "1.2.3";
        using var folder = new TemporaryDirectory( );
        var app = Path.Combine( folder.Root, MacBundleNames.App );
        var main = MacBundleNames.ExecutableIn( app );
        var companion = Path.Combine( Path.GetDirectoryName( main )!, ConfiguratorProfileNames.CompanionDirectory,
            ConfiguratorProfileNames.BundledExecutable );
        var calls = Path.Combine( folder.Root, "version-calls" );
        File.WriteAllText( calls, "" );

        WriteExecutable( main, $$"""
            #!/bin/sh
            case "$1" in
                --help) printf 'Wayscriber\n' ;;
                --version|-V)
                    printf '%s\t%s\n' "${0##*/}" "$1" >> version-calls
                    if [ "$1" = "{{wrongFlag}}" ]; then
                        printf '1.2.30\n'
                    else
                        printf '{{version}}\n'
                    fi ;;
                *) exit 2 ;;
            esac
            """ );

        WriteExecutable( companion, $"#!/bin/sh\nprintf '{version}\\n'\n" );

        var check = typeof( MacPreviewBundle ).GetMethod( "CheckExtracted", BindingFlags.NonPublic | BindingFlags.Static );
        var run = Assert.IsAssignableFrom<Task>( check?.Invoke( null, [folder.Root, app, version, MacSigning.AdHoc] ) );
        if ( wrongFlag is not null )
        {
            var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) => run );

            Assert.Contains( wrongFlag, error.Message, StringComparison.Ordinal );

            return;
        }

        await run;

        Assert.Equal( ["wayscriber\t--version", "wayscriber\t-V"], File.ReadAllLines( calls ) );
    }

    [UnsupportedOSPlatform( "windows" )]
    private static void WriteExecutable( string path, string script )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, script );
        File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserExecute );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task CapturedSourcePatchAppliesTextAndBinaryChangesWithItsFinalNewline( )
    {
        using var folder = new TemporaryDirectory( );
        var text = Path.Combine( folder.Root, "text.txt" );
        var binary = Path.Combine( folder.Root, "binary.dat" );
        File.WriteAllText( text, "before\n" );
        File.WriteAllBytes( binary, [0, 1, 2] );
        await Git( folder.Root, "init", "--quiet" );
        await Git( folder.Root, "add", "." );
        await Git( folder.Root, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--quiet", "-m", "Fixture" );
        File.WriteAllText( text, "after\n" );
        File.WriteAllBytes( binary, [0, 3, 4] );
        var patch = Path.Combine( folder.Root, "source.patch" );
        await MacPreviewBundle.RunToFile( folder.Root, "git", patch, MacPreviewBundle.SourcePatchArguments );
        Assert.Equal( ( byte ) '\n', File.ReadAllBytes( patch )[^1] );
        await Git( folder.Root, "checkout", "--", "text.txt", "binary.dat" );
        await Git( folder.Root, "apply", "--check", patch );
        await Git( folder.Root, "apply", patch );
        Assert.Equal( "after\n", File.ReadAllText( text ) );
        Assert.Equal( new byte[] { 0, 3, 4 }, File.ReadAllBytes( binary ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task CapturedOutputKeepsDiagnosticsOutAndPreservesTrailingBytes( )
    {
        using var folder = new TemporaryDirectory( );
        var path = Path.Combine( folder.Root, "source.patch" );
        await MacPreviewBundle.RunToFile( folder.Root, "/bin/sh", path, "-c", "printf 'patch \\n\\n'; printf 'warning\\n' >&2" );
        Assert.Equal( "patch \n\n", File.ReadAllText( path ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task FailedPatchWriteStopsTheCommandInsteadOfWaitingOnAFullPipe( )
    {
        using var folder = new TemporaryDirectory( );
        await using var output = new FailingStream( );
        var capture = MacPreviewBundle.RunToStream( folder.Root, "/usr/bin/yes", output );
        var finished = await Task.WhenAny( capture, Task.Delay( TimeSpan.FromSeconds( HangTimeoutSeconds ), TestContext.Current.CancellationToken ) );
        Assert.Same( capture, finished );
        await Assert.ThrowsAsync<IOException>( ( ) => capture );
    }

    [Fact]
    [Trait( "Category", "Mac" )]
    public async Task Arm64InTheFolderNameCannotMakeAnX64LibraryPass( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "This test exercises macOS behaviour." );

        using var folder = new TemporaryDirectory( "mac-arm64-" );
        var path = Path.Combine( folder.Root, "test.dylib" );
        File.WriteAllBytes( path, Convert.FromHexString( "CFFAEDFE07000001030000000600000000000000000000000000000000000000" ) );
        await Assert.ThrowsAsync<InvalidOperationException>( ( ) => MacPreviewBundle.RequireArm64( folder.Root, path ) );
        File.WriteAllBytes( path, Convert.FromHexString( "CFFAEDFE0C000001000000000600000000000000000000000000000000000000" ) );
        await MacPreviewBundle.RequireArm64( folder.Root, path );
    }

    [Theory]
    [InlineData( "CFFAEDFE00000000", true )]
    [InlineData( "CAFEBABE00000000", true )]
    [InlineData( "CAFEBABF00000000", true )]
    [InlineData( "4D5A000000000000", false )]
    [InlineData( "7B2261223A317D", false )]
    [InlineData( "00", false )]
    public void OnlyNativeMacCodeGoesIntoCodeLocations( string header, bool expected )
    {
        using var folder = new TemporaryDirectory( );
        var path = Path.Combine( folder.Root, "item" );
        File.WriteAllBytes( path, Convert.FromHexString( header ) );
        Assert.Equal( expected, MacPreviewBundle.IsMachO( path ) );
    }

    private static async Task Git( string directory, params string[] arguments )
    {
        var start = new ProcessStartInfo( "git" ) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach ( var argument in arguments )
        {
            start.ArgumentList.Add( argument );
        }

        using var process = Process.Start( start );
        Assert.NotNull( process );
        var stdout = process.StandardOutput.ReadToEndAsync( );
        var stderr = process.StandardError.ReadToEndAsync( );
        await process.WaitForExitAsync( );
        var diagnostics = await stdout + await stderr;
        Assert.True( process.ExitCode == 0, diagnostics );
    }

    private sealed class FailingStream : MemoryStream
    {
        public override ValueTask WriteAsync( ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default ) =>
            throw new IOException( "Injected full disk" );
    }

    private const int HangTimeoutSeconds = 30;
}
