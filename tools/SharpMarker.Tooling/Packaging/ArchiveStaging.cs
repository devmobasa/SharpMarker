using System.Globalization;

namespace SharpMarker.Tooling;

/// <summary>
/// Lays out a release archive's top directory from the two published executables, as the packaging contract describes it: the overlay
/// and its native libraries in <c>lib/&lt;package&gt;/</c> with the Configurator's payload in <c>configurator/</c> beside it, links in
/// <c>bin/</c>, the user service, desktop entries, Wayscriber's icon set, the licences once and short notes. The
/// library folder is recorded and verified with <see cref="ReleaseBundle"/>, as <c>install-local.sh</c> records its releases.
/// </summary>
public sealed class ArchiveStaging( PackageIdentity identity, string version, SourceRevision source, string root )
{
    public const string IconFolder = "packaging/icons";

    /// <summary>The file stem of the overlay's icons in <see cref="IconFolder"/>: <c>application-16.png</c>, <c>application.svg</c>.</summary>
    public const string ApplicationIcons = "application";

    /// <summary>The file stem of the Configurator's icons in <see cref="IconFolder"/>.</summary>
    public const string ConfiguratorIcons = "configurator";

    /// <summary>The PNG size installed in <c>share/pixmaps</c> for desktops that do not read icon themes.</summary>
    private const int PixmapSize = 128;

    private const string CompletionSources = "packaging/completions";

    private const string NativeLibraryPattern = "*.so";

    private const string Licence = "LICENSE";

    private const string Notices = "THIRD-PARTY-NOTICES.md";

    private const string LicenceTexts = "licenses";

    private const string AppsContext = "apps";

    private const string StatusContext = "status";

    private const string ScalableFolder = "scalable";

    private const string SymbolicFolder = "symbolic";

    private const string SymbolicSuffix = "-symbolic";

    private const string PngExtension = ".png";

    private const string SvgExtension = ".svg";

    private static readonly string[] NoticeFiles = [Licence, Notices, LicenceTexts];

    /// <summary>The pixel sizes of Wayscriber's PNG icons, installed under <c>hicolor/&lt;size&gt;x&lt;size&gt;/</c>.</summary>
    public static IReadOnlyList<int> IconSizes { get; } = [16, 19, 22, 24, 38, 64, 128];

    /// <summary>
    /// Stages the release in <paramref name="work"/>, holds its binaries to the glibc floor, packs the archive into <paramref name="output"/>,
    /// checks it against the packaging contract and records it in the release manifest.
    /// </summary>
    public async Task<string> Build( PublishedExecutables published, string work, string output, string architecture )
    {
        var release = ReleaseManifest.SourceOf( source );
        ReleaseManifest.RequireFor( output, identity, version, release );

        var top = Path.Combine( work, ReleaseArchive.TopDirectory( identity, version, architecture ) );
        Stage( published, top );

        await RequireGlibcFloor( top )
            .ConfigureAwait( false );

        var archive = Path.Combine( output, ReleaseArchive.FileName( identity, version, architecture ) );
        ReleaseTarball.Write( top, archive, source.CommitTime );
        ReleaseArchiveLayout.Require( archive, identity, version, architecture );

        ReleaseManifest.Record( output, identity, version, release, archive, ReleaseManifest.ArchiveKind, architecture );

        return archive;
    }

    /// <summary>Stages the archive's top directory at <paramref name="top"/>, which must not exist yet.</summary>
    public void Stage( PublishedExecutables published, string top )
    {
        if ( Directory.Exists( top ) || File.Exists( top ) )
        {
            throw new IOException( "The staging folder already exists: " + top );
        }

        RequireOneNoticeSet( published );

        Library( published, top );
        Launchers( top );
        Integration( top );
        Completions( top );
        Icons( top );
        Licences( published.AppFolder, top );
        Documentation( top );
        OpenFolders( top );
        Record( top );
    }

    /// <summary>A release may not need a newer glibc than the floor; a development build only warns.</summary>
    private async Task RequireGlibcFloor( string top )
    {
        var needs = await ElfNeeds
            .Scan( top )
            .ConfigureAwait( false );

        var problem = PackageDependencies.GlibcProblem( needs.Values );
        if ( problem is null )
        {
            return;
        }

        if ( !source.Development )
        {
            throw new InvalidDataException( problem );
        }

        Console.Error.WriteLine( "Warning: " + problem );
    }

    private static void RequireOneNoticeSet( PublishedExecutables published )
    {
        var app = NoticeInventory( published.AppFolder );
        var configurator = NoticeInventory( published.ConfiguratorFolder );
        if ( app.Count == 0 || !app.SequenceEqual( configurator ) )
        {
            throw new InvalidDataException( "The overlay and the Configurator must ship the same licence, notices and licence texts." );
        }
    }

    /// <summary>The licence, the notice index and each licence text of a published folder, with its SHA-256, in name order.</summary>
    private static List<string> NoticeInventory( string folder )
    {
        var texts = Path.Combine( folder, LicenceTexts );
        var files = Directory.Exists( texts ) ? Directory.EnumerateFiles( texts ) : [];

        return files
            .Prepend( Path.Combine( folder, Licence ) )
            .Prepend( Path.Combine( folder, Notices ) )
            .Where( File.Exists )
            .Select( file => Path.GetRelativePath( folder, file ) + "\t" + ReleaseChecksums.Hash( file ) )
            .Order( StringComparer.Ordinal )
            .ToList( );
    }

    private void Library( PublishedExecutables published, string top )
    {
        var library = Path.Combine( top, ArchivePaths.Library( identity ) );
        var natives = Directory.GetFiles( published.AppFolder, NativeLibraryPattern );
        if ( natives.Length == 0 )
        {
            throw new IOException( "The Native AOT publish produced no native support libraries in " + published.AppFolder );
        }

        Copy( published.App, Path.Combine( library, identity.Binary ), ReleaseTarball.ExecutableMode );
        foreach ( var native in natives )
        {
            Copy( native, Path.Combine( library, Path.GetFileName( native ) ), ReleaseTarball.ExecutableMode );
        }

        var configurator = Path.Combine( library, ArchivePaths.ConfiguratorFolder );
        CopyPayload( published.ConfiguratorFolder, configurator );

        var executable = Path.Combine( configurator, NativePublish.ConfiguratorExecutable );
        File.Move( executable, Path.Combine( configurator, NativePublish.ReleaseConfiguratorExecutable ) );
    }

    /// <summary>The Configurator's published folder without its notices, which the release installs once in its licence folder.</summary>
    private static void CopyPayload( string source, string destination )
    {
        var files = Directory
            .EnumerateFiles( source, "*", SearchOption.AllDirectories )
            .Where( file => !NoticeFiles.Contains( Path.GetRelativePath( source, file ).Split( '/' )[0] ) );

        foreach ( var file in files )
        {
            var mode = IsExecutable( file ) ? ReleaseTarball.ExecutableMode : ReleaseTarball.ReadableMode;
            Copy( file, Path.Combine( destination, Path.GetRelativePath( source, file ) ), mode );
        }
    }

    /// <summary>A published file its owner may run, such as the executable or a native library, stays executable for everyone.</summary>
    private static bool IsExecutable( string file ) => (FileModes.Get( file ) & UnixFileMode.UserExecute) != 0 || ElfNeeds.IsElf( file );

    private void Launchers( string top )
    {
        var bin = Path.Combine( top, ArchivePaths.Bin );
        var library = "../" + ArchivePaths.Library( identity );
        Directory.CreateDirectory( bin );

        File.CreateSymbolicLink( Path.Combine( bin, identity.Binary ), $"{library}/{identity.Binary}" );
        File.CreateSymbolicLink( Path.Combine( bin, identity.ConfiguratorBinary ),
            $"{library}/{ArchivePaths.ConfiguratorFolder}/{NativePublish.ReleaseConfiguratorExecutable}" );
    }

    private void Integration( string top )
    {
        var applications = Path.Combine( top, ArchivePaths.Applications );

        Write( Path.Combine( top, ArchivePaths.UserUnits, identity.Service ), DesktopIntegration.Service( identity ) );
        Write( Path.Combine( applications, identity.DesktopFile ), DesktopIntegration.DesktopEntry( identity ) );
        Write( Path.Combine( applications, identity.ConfiguratorDesktopFile ), DesktopIntegration.ConfiguratorEntry( identity ) );
    }

    private void Completions( string top )
    {
        foreach ( var (shell, destination) in ArchivePaths.Completions( identity ) )
        {
            var script = File.ReadAllText( Path.Combine( root, CompletionSources, shell ) );
            var named = NameCompletionLauncher( script, identity.Binary );

            Write( Path.Combine( top, destination ), named );
        }
    }

    private static string NameCompletionLauncher( string script, string binary )
    {
        var launcher = SharpMarker.Config.PathNames.Wayscriber;

        return script
            .Replace( $"_{launcher}()", $"_{binary}()", StringComparison.Ordinal )
            .Replace( $"complete -F _{launcher} {launcher}", $"complete -F _{binary} {binary}", StringComparison.Ordinal )
            .Replace( $"#compdef {launcher}", $"#compdef {binary}", StringComparison.Ordinal )
            .Replace( $"complete --command {launcher} ", $"complete --command {binary} ", StringComparison.Ordinal );
    }

    /// <summary>Wayscriber's icon placement: apps and status PNGs per size, a pixmap of each, the scalable and the symbolic SVGs.</summary>
    private void Icons( string top )
    {
        var hicolor = Path.Combine( top, ArchivePaths.Hicolor );
        var pixmaps = Path.Combine( top, ArchivePaths.Pixmaps );
        foreach ( var size in IconSizes )
        {
            var folder = Path.Combine( hicolor, string.Create( CultureInfo.InvariantCulture, $"{size}x{size}" ) );

            CopyIcon( Png( ApplicationIcons, size ), Path.Combine( folder, AppsContext, identity.Icon + PngExtension ) );
            CopyIcon( Png( ApplicationIcons, size ), Path.Combine( folder, StatusContext, identity.Icon + PngExtension ) );
            CopyIcon( Png( ConfiguratorIcons, size ), Path.Combine( folder, AppsContext, identity.ConfiguratorIcon + PngExtension ) );
        }

        CopyIcon( Png( ApplicationIcons, PixmapSize ), Path.Combine( pixmaps, identity.Icon + PngExtension ) );
        CopyIcon( Png( ConfiguratorIcons, PixmapSize ), Path.Combine( pixmaps, identity.ConfiguratorIcon + PngExtension ) );

        var scalable = Path.Combine( hicolor, ScalableFolder, AppsContext );
        CopyIcon( ApplicationIcons + SvgExtension, Path.Combine( scalable, identity.Icon + SvgExtension ) );
        CopyIcon( ConfiguratorIcons + SvgExtension, Path.Combine( scalable, identity.ConfiguratorIcon + SvgExtension ) );

        var symbolic = identity.Icon + SymbolicSuffix + SvgExtension;
        CopyIcon( ApplicationIcons + SymbolicSuffix + SvgExtension, Path.Combine( hicolor, SymbolicFolder, AppsContext, symbolic ) );
    }

    private static string Png( string set, int size ) => string.Create( CultureInfo.InvariantCulture, $"{set}-{size}{PngExtension}" );

    private void CopyIcon( string name, string destination ) => Copy( Path.Combine( root, IconFolder, name ), destination, ReleaseTarball.ReadableMode );

    private void Licences( string published, string top )
    {
        var folder = Path.Combine( top, ArchivePaths.Licences, identity.Package );
        Copy( Path.Combine( published, Licence ), Path.Combine( folder, Licence ), ReleaseTarball.ReadableMode );
        Copy( Path.Combine( published, Notices ), Path.Combine( folder, Notices ), ReleaseTarball.ReadableMode );

        foreach ( var text in Directory.EnumerateFiles( Path.Combine( published, LicenceTexts ) ) )
        {
            Copy( text, Path.Combine( folder, LicenceTexts, Path.GetFileName( text ) ), ReleaseTarball.ReadableMode );
        }
    }

    private void Documentation( string top )
    {
        var values = PackageTemplates.Values( identity, version, source );
        var notes = PackageTemplates.RenderFile( root, PackageTemplates.Notes, values );

        Write( Path.Combine( top, ArchivePaths.Documentation, identity.Package, PackageTemplates.Notes ), notes );
    }

    /// <summary>Every folder of the release is readable and searchable by everyone, whatever the umask that created it.</summary>
    private static void OpenFolders( string top )
    {
        var folders = Directory
            .EnumerateDirectories( top, "*", SearchOption.AllDirectories )
            .Prepend( top );

        foreach ( var folder in folders )
        {
            FileModes.Set( folder, ReleaseTarball.ExecutableMode );
        }
    }

    /// <summary>Marks and records the library folder as <c>install-local.sh</c> does, then verifies the record against the files.</summary>
    private void Record( string top )
    {
        var library = Path.Combine( top, ArchivePaths.Library( identity ) );
        Write( Path.Combine( library, ReleaseBundle.Marker ), "" );

        ReleaseBundle.Record( library );
        FileModes.Set( Path.Combine( library, ReleaseBundle.Manifest ), ReleaseTarball.ReadableMode );

        if ( !ReleaseBundle.Verify( library ) )
        {
            throw new InvalidDataException( "The staged library folder does not match its recorded manifest: " + library );
        }
    }

    private static void Copy( string source, string destination, UnixFileMode mode )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( destination )! );
        File.Copy( source, destination, overwrite: false );
        FileModes.Set( destination, mode );
    }

    private static void Write( string path, string text )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, text );
        FileModes.Set( path, ReleaseTarball.ReadableMode );
    }
}
