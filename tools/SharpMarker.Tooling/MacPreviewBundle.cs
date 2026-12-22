using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// Builds Wayscriber.app for Apple silicon from the macOS app and the Configurator and archives it with ditto, beside a SHA-256 file. A
/// local build is signed ad hoc and its archive is named unsigned; a release signed with a Developer ID is notarized and stapled first.
/// The archive is extracted again and checked there: its signature, Gatekeeper's verdict on a notarized app, and both executables'
/// version output. Neither the build nor the check installs the app or opens a window.
/// </summary>
public static partial class MacPreviewBundle
{
    public static async Task<int> Build( string root, string output, string dotnet, MacSigning signing )
    {
        if ( !OperatingSystem.IsMacOSVersionAtLeast( MinimumMacVersion ) || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            throw new ArgumentException( "Build the Mac bundle on Apple Silicon with macOS 26 or later." );
        }

        root = Path.GetFullPath( root );
        output = Path.GetFullPath( output );
        if ( Directory.Exists( output ) || File.Exists( output ) )
        {
            throw new ArgumentException( "Choose a new output folder; packaging never overwrites an existing artifact." );
        }

        var project = Path.Combine( root, "spikes", "DesktopPreview.Mac", "SharpMarker.DesktopPreview.Mac.csproj" );
        if ( !File.Exists( project ) )
        {
            throw new ArgumentException( "The root must contain the DesktopPreview.Mac project." );
        }

        var version = PackageIdentity.ReleaseVersionOf( root );
        Directory.CreateDirectory( output );
        var publish = Path.Combine( output, "publish" );
        await Run( root, dotnet, "publish", project, "-c", "Release", "-m:1", "-r", "osx-arm64", "--self-contained", "true", "-o", publish,
                "-p:PublishSingleFile=true", "-p:DebugType=None", "-p:PublishAot=false" )
            .ConfigureAwait( false );

        var companionProject = Path.Combine( root, "src", ConfiguratorProfileNames.Executable, ConfiguratorProfileNames.Executable + ".csproj" );
        await Run( root, dotnet, "publish", companionProject, "-c", "Release", "-m:1", "-r", "osx-arm64", "--self-contained", "true",
                "-o", Path.Combine( publish, ConfiguratorProfileNames.CompanionDirectory ),
                "-p:PublishSingleFile=true", "-p:DebugType=None", "-p:PublishAot=false" )
            .ConfigureAwait( false );

        var app = Path.Combine( output, AppName );
        CreateBundle( publish, app, root );
        await RecordSource( root, Path.Combine( app, "Contents", "Resources" ), dotnet )
            .ConfigureAwait( false );
        await Sign( root, output, app, signing )
            .ConfigureAwait( false );

        var archive = ReleaseAssets.MacArchive( version, signing.IsNotarized );
        var extracted = await ArchiveBundle( root, output, app, archive )
            .ConfigureAwait( false );
        await CheckExtracted( root, extracted, version, signing )
            .ConfigureAwait( false );

        Console.WriteLine( "Signed and archive-verified: " + Path.Combine( output, archive ) );
        Console.WriteLine( signing.IsNotarized
            ? "Signed with a Developer ID, notarized and stapled; Gatekeeper accepts the extracted copy."
            : "Signed ad hoc: Gatekeeper refuses it on another Mac until the user allows it in Privacy & Security." );

        return 0;
    }

    /// <summary>A Developer ID build is signed inside out and notarized; a local one is signed ad hoc, file by file.</summary>
    private static async Task Sign( string root, string output, string app, MacSigning signing )
    {
        if ( signing.IsNotarized )
        {
            await SignForRelease( root, app, signing )
                .ConfigureAwait( false );
            await Notarize( root, output, app, signing )
                .ConfigureAwait( false );

            return;
        }

        await SignCode( root, Path.Combine( app, "Contents", "MacOS" ) )
            .ConfigureAwait( false );
        await Run( root, Codesign, "--force", "--sign", "-", app )
            .ConfigureAwait( false );
    }

    private static void CreateBundle( string publish, string app, string root )
    {
        var contents = Path.Combine( app, "Contents" );
        var code = Path.Combine( contents, "MacOS" );
        var resources = Path.Combine( contents, "Resources" );
        Directory.CreateDirectory( code );
        Directory.CreateDirectory( resources );
        foreach ( var file in Directory.EnumerateFiles( publish ) )
        {
            var name = AppFileName( Path.GetFileName( file ) );
            File.Copy( file, Path.Combine( IsMachO( file ) ? code : resources, name ) );
        }

        var companion = Path.Combine( publish, ConfiguratorProfileNames.CompanionDirectory );
        if ( Directory.EnumerateDirectories( publish ).Any( directory => directory != companion ) ||
             !File.Exists( Path.Combine( code, MacBundleNames.Executable ) ) )
        {
            throw new InvalidOperationException( "Unexpected publish layout. Inspect native assets and content before signing." );
        }

        StageCompanion( companion, code, resources );
        WriteManifest( Path.Combine( contents, "Info.plist" ), root );
        WritePermissionStrings( resources );
        StageIcon( root, resources );
        CopyLicenses( root, resources );
        CopyPackageLicenses( Path.Combine( root, "src", ConfiguratorProfileNames.Executable, "obj", "project.assets.json" ),
            Path.Combine( resources, LicensesDirectory ) );
    }

    /// <summary>The app's executable takes the product name Activity Monitor and the Dock show; its other files keep theirs.</summary>
    private static string AppFileName( string name ) => name == MacBundleNames.PublishedExecutable ? MacBundleNames.Executable : name;

    private static void StageIcon( string root, string resources )
    {
        var source = Path.Combine( root, MacBundleNames.IconSource );
        if ( !File.Exists( source ) )
        {
            throw new InvalidOperationException( $"Missing {MacBundleNames.IconSource}. Render it with tools/RenderMacAppIcon.cs." );
        }

        File.Copy( source, Path.Combine( resources, MacBundleNames.Icon ) );
    }

    private static void CopyLicenses( string root, string resources )
    {
        var destination = Path.Combine( resources, "licenses" );
        Directory.CreateDirectory( destination );
        CopyPackageLicenses( Path.Combine( root, "spikes", "DesktopPreview.Mac", "obj", "project.assets.json" ), destination );
        foreach ( var file in Directory.EnumerateFiles( Path.Combine( root, LicensesDirectory ) ) )
        {
            File.Copy( file, Path.Combine( destination, Path.GetFileName( file ) ) );
        }

        foreach ( var notice in new[] { "LICENSE", "THIRD-PARTY-NOTICES.md" } )
        {
            File.Copy( Path.Combine( root, notice ), Path.Combine( resources, notice ) );
        }
    }

    private static void CopyPackageLicenses( string assetsPath, string destination )
    {
        using var assets = JsonDocument.Parse( File.ReadAllText( assetsPath ) );
        var folders = ReadPackageFolders( assets );
        foreach ( var library in assets.RootElement.GetProperty( "libraries" ).EnumerateObject( ) )
        {
            if ( library.Value.GetProperty( "type" ).GetString( ) != "package" )
            {
                continue;
            }

            var path = library.Value.GetProperty( "path" ).GetString( );
            if ( path is null )
            {
                throw new InvalidOperationException( "A resolved package has no cache path." );
            }

            var package = folders
                .Select( folder => Path.Combine( folder, path ) )
                .First( Directory.Exists );
            foreach ( var item in library.Value.GetProperty( "files" ).EnumerateArray( ) )
            {
                var name = item.GetString( );
                if ( name is null || name.Contains( '/', StringComparison.Ordinal ) || !IsLicenseName( name ) )
                {
                    continue;
                }

                File.Copy( Path.Combine( package, name ), Path.Combine( destination, library.Name.Replace( '/', '-' ) + "-" + name ), overwrite: true );
            }
        }
    }

    private static string[] ReadPackageFolders( JsonDocument assets ) => assets.RootElement
        .GetProperty( "packageFolders" )
        .EnumerateObject( )
        .Select( folder => folder.Name )
        .ToArray( );

    private static bool IsLicenseName( string name ) => name.StartsWith( "LICENSE", StringComparison.OrdinalIgnoreCase ) ||
                                                       name.StartsWith( "LICENCE", StringComparison.OrdinalIgnoreCase ) ||
                                                       name.StartsWith( "THIRD-PARTY-NOTICES", StringComparison.OrdinalIgnoreCase );

    private static async Task SignCode( string root, string code )
    {
        var companion = Path.Combine( code, ConfiguratorProfileNames.CompanionDirectory );
        if ( Directory.Exists( companion ) )
        {
            await SignCode( root, companion )
                .ConfigureAwait( false );
        }

        foreach ( var file in Directory.EnumerateFiles( code ) )
        {
            await RequireArm64( root, file )
                .ConfigureAwait( false );

            if ( IsVendorSigned( file ) )
            {
                await RequireVendorSignature( root, file )
                    .ConfigureAwait( false );
            }
            else
            {
                await Run( root, Codesign, "--force", "--sign", "-", file )
                    .ConfigureAwait( false );
            }
        }

        RequireNativeLibraries( code );
    }

    private static void RequireNativeLibraries( string code )
    {
        foreach ( var library in new[] { SkiaLibrary, HarfBuzzLibrary, AvaloniaLibrary } )
        {
            if ( !File.Exists( Path.Combine( code, library ) ) )
            {
                throw new InvalidOperationException( "Missing native library: " + library );
            }
        }
    }

    /// <summary>The Skia and HarfBuzz libraries arrive signed by Microsoft; an ad-hoc build keeps that signature.</summary>
    private static bool IsVendorSigned( string file ) => Path.GetFileName( file ) is SkiaLibrary or HarfBuzzLibrary;

    private static async Task RequireVendorSignature( string root, string file )
    {
        await Run( root, Codesign, "--verify", "--strict", "--verbose=2", file )
            .ConfigureAwait( false );

        var signature = await Run( root, Codesign, "--display", "--verbose=4", file )
            .ConfigureAwait( false );

        if ( !signature.StandardError.Contains( "Authority=Developer ID Application: Microsoft Corporation", StringComparison.Ordinal ) )
        {
            throw new InvalidOperationException( "Expected Microsoft's vendor signature on " + file );
        }
    }

    /// <summary>Archives the signed app with ditto, extracts the archive again and returns the extracted app after verifying it.</summary>
    private static async Task<string> ArchiveBundle( string root, string output, string app, string archiveName )
    {
        await Run( root, Codesign, "--verify", "--deep", "--strict", "--verbose=2", app )
            .ConfigureAwait( false );
        await Run( root, Codesign, "--display", "--verbose=4", app )
            .ConfigureAwait( false );

        var archive = Path.Combine( output, archiveName );
        await Run( root, Ditto, "-c", "-k", "--keepParent", app, archive )
            .ConfigureAwait( false );

        var roundTrip = Path.Combine( output, "archive-check" );
        await Run( root, Ditto, "-x", "-k", archive, roundTrip )
            .ConfigureAwait( false );
        var extracted = Path.Combine( roundTrip, AppName );
        await Run( root, Codesign, "--verify", "--deep", "--strict", "--verbose=2", extracted )
            .ConfigureAwait( false );

        await using ( var stream = File.OpenRead( archive ) )
        {
            var digest = await SHA256.HashDataAsync( stream )
                .ConfigureAwait( false );
            var line = ReleaseAssets.ChecksumLine( Convert.ToHexStringLower( digest ), archiveName );
            await File.WriteAllTextAsync( archive + ReleaseAssets.ChecksumSuffix, line )
                .ConfigureAwait( false );
        }

        return extracted;
    }

    private static async Task RecordSource( string root, string resources, string dotnet )
    {
        var revision = await Run( root, "git", "rev-parse", "HEAD" )
            .ConfigureAwait( false );
        var status = await Run( root, "git", "status", "--short" )
            .ConfigureAwait( false );
        await RunToFile( root, "git", Path.Combine( resources, SourcePatch ), SourcePatchArguments )
            .ConfigureAwait( false );
        var sdk = await Run( root, dotnet, "--version" )
            .ConfigureAwait( false );
        await File.WriteAllTextAsync( Path.Combine( resources, "build.txt" ),
                $"Revision: {revision.StandardOutput.TrimEnd( )}\nStatus:\n{status.StandardOutput.TrimEnd( )}\n" +
                $"SDK: {sdk.StandardOutput.TrimEnd( )}\n{RuntimeInformation.OSDescription}\nBuilt UTC: {DateTimeOffset.UtcNow:O}\n" )
            .ConfigureAwait( false );
    }

    internal static bool IsMachO( string path )
    {
        using var file = File.OpenRead( path );
        Span<byte> magic = stackalloc byte[sizeof( uint )];
        if ( file.Read( magic ) != magic.Length )
        {
            return false;
        }

        var value = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian( magic );

        return value is 0xfeedfacf or 0xcffaedfe or 0xcafebabe or 0xbebafeca or 0xcafebabf or 0xbfbafeca;
    }

    internal static void WriteManifest( string path, string root )
    {
        var version = PackageIdentity.ReleaseVersionOf( root );

        var dictionary = new XElement( "dict",
            Entry( "CFBundleIdentifier", MacBundleNames.Identifier ),
            Entry( "CFBundleName", BuildInfo.ProductName ),
            Entry( "CFBundleDisplayName", BuildInfo.ProductName ),
            Entry( "CFBundleExecutable", MacBundleNames.Executable ),
            Entry( "CFBundleIconFile", MacBundleNames.Icon ),
            Entry( "CFBundlePackageType", "APPL" ),
            Entry( "CFBundleShortVersionString", version ),
            Entry( "CFBundleVersion", "1" ),
            Entry( "LSMinimumSystemVersion", MinimumSystemVersion ),
            Entry( ScreenCaptureUsage, MacCapturePermissionText.For( UiLanguageNames.English ).Purpose ),
            new XElement( "key", "UTExportedTypeDeclarations" ),
            new XElement( "array", EditableShapeTypeDeclaration( ) ),
            new XElement( "key", "NSHighResolutionCapable" ), new XElement( "true" ),
            new XElement( "key", "LSUIElement" ), new XElement( "false" ) );

        SavePropertyList( path, dictionary );
    }

    private const string ScreenCaptureUsage = "NSScreenCaptureUsageDescription";

    private const string PermissionStrings = "InfoPlist.strings";

    private const string EnglishResources = "en.lproj";

    private const string SimplifiedChineseResources = "zh-Hans.lproj";

    internal static void WritePermissionStrings( string resources )
    {
        WritePermissionStrings( resources, EnglishResources, UiLanguageNames.English );
        WritePermissionStrings( resources, SimplifiedChineseResources, UiLanguageNames.SimplifiedChinese );
    }

    private static void WritePermissionStrings( string resources, string locale, string language )
    {
        var directory = Directory.CreateDirectory( Path.Combine( resources, locale ) );
        var dictionary = new XElement( "dict", Entry( ScreenCaptureUsage, MacCapturePermissionText.For( language ).Purpose ) );
        SavePropertyList( Path.Combine( directory.FullName, PermissionStrings ), dictionary );
    }

    private static void SavePropertyList( string path, XElement dictionary )
    {
        new XDocument( new XDeclaration( "1.0", "UTF-8", null ),
                new XDocumentType( "plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null ),
                new XElement( "plist", new XAttribute( "version", "1.0" ), dictionary ) )
            .Save( path );
    }

    private static XElement EditableShapeTypeDeclaration( )
    {
        return new( "dict",
            Entry( "UTTypeIdentifier", "cs.wayscriber.shapes" ),
            Entry( "UTTypeDescription", "Wayscriber editable shapes" ),
            new XElement( "key", "UTTypeConformsTo" ),
            new XElement( "array", new XElement( "string", "public.json" ) ),
            new XElement( "key", "UTTypeTagSpecification" ),
            new XElement( "dict", Entry( "public.mime-type", "application/x-wayscriber-shapes" ) ) );
    }

    private static IEnumerable<XElement> Entry( string key, string value ) => [new( "key", key ), new( "string", value )];

    private const int MinimumMacVersion = 26;

    private const string MinimumSystemVersion = "26.0";

    private const string SourcePatch = "source.patch";

    private const string LicensesDirectory = "licenses";

    /// <summary>The local changes recorded in the bundle; --no-ext-diff keeps a configured external diff tool from replacing git's patch.</summary>
    internal static readonly string[] SourcePatchArguments = ["diff", "--no-ext-diff", "HEAD", "--binary"];

    private const string AppName = MacBundleNames.App;

    private const string SkiaLibrary = "libSkiaSharp.dylib";

    private const string HarfBuzzLibrary = "libHarfBuzzSharp.dylib";

    private const string AvaloniaLibrary = "libAvaloniaNative.dylib";

    private const string Codesign = "/usr/bin/codesign";

    private const string Ditto = "/usr/bin/ditto";
}
