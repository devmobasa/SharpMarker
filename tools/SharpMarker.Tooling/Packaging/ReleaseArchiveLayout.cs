using System.Formats.Tar;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>
/// Checks a release archive against the packaging contract before a recipe points at it: one top directory holding a <c>/usr</c> tree
/// of <c>bin</c>, <c>lib</c> and <c>share</c> and nothing else; the identity's executables, native libraries, service, desktop
/// entries, icon, licences and notes; relative links that stay inside; no <c>source-checkout</c> marker; and no installed file named
/// after anything but the identity, so the packages install beside every other package, the Rust Wayscriber ones included.
/// </summary>
public static class ReleaseArchiveLayout
{
    private const int MaximumLinkHops = 8;

    private const string NativeLibrarySuffix = ".so";

    private const string SymbolicIconSuffix = "-symbolic";

    /// <summary>
    /// The folders a release shares with other packages: the <c>/usr</c> tree's own and the icon theme's. Every other folder must be the
    /// identity's own, <c>lib/&lt;package&gt;</c>, <c>share/licenses/&lt;package&gt;</c> or <c>share/doc/&lt;package&gt;</c>, or below one.
    /// </summary>
    private static readonly string[] SharedFolders =
    [
        "bin", "lib", "lib/systemd", "lib/systemd/user", "share", "share/applications", "share/doc", "share/icons", "share/icons/hicolor",
        "share/licenses", "share/pixmaps", "share/bash-completion", "share/zsh", "share/fish",
        ArchivePaths.BashCompletions, ArchivePaths.ZshCompletions, ArchivePaths.FishCompletions
    ];

    /// <summary>A size, scalable or symbolic folder of the hicolor theme, or its apps or status folder.</summary>
    private static readonly Regex IconFolder = new( "^share/icons/hicolor/([0-9]+x[0-9]+|scalable|symbolic)(/(apps|status))?$", RegexOptions.CultureInvariant );

    private sealed record Entry( TarEntryType Type, string LinkTarget, UnixFileMode Mode )
    {
        public bool IsRegular => Type is TarEntryType.RegularFile or TarEntryType.V7RegularFile;

        public bool IsExecutable => IsRegular && (Mode & UnixFileMode.UserExecute) != 0;
    }

    public static IReadOnlyList<string> Problems( string archive, PackageIdentity identity, string version, string architecture )
    {
        var top = ReleaseArchive.TopDirectory( identity, version, architecture );
        var problems = new List<string>( );
        var entries = Read( archive, top, problems );

        problems.AddRange( Required( entries, identity ) );
        problems.AddRange( Launchers( entries, identity ) );
        problems.AddRange( Links( entries ) );
        problems.AddRange( Ownership( entries, identity ) );

        return problems;
    }

    /// <summary>Throws with every problem when the archive does not meet the contract.</summary>
    public static void Require( string archive, PackageIdentity identity, string version, string architecture )
    {
        var problems = Problems( archive, identity, version, architecture );
        if ( problems.Count > 0 )
        {
            throw new InvalidDataException( "The release archive does not meet the packaging contract:\n" + string.Join( '\n', problems ) );
        }
    }

    private static Dictionary<string, Entry> Read( string archive, string top, List<string> problems )
    {
        var entries = new Dictionary<string, Entry>( StringComparer.Ordinal );
        using var file = File.OpenRead( archive );
        using var gzip = new GZipStream( file, CompressionMode.Decompress );
        using var reader = new TarReader( gzip );
        while ( reader.GetNextEntry( ) is { } entry )
        {
            var relative = Relative( entry.Name, top );
            if ( relative is null )
            {
                problems.Add( "Outside the top directory " + top + ": " + entry.Name );

                continue;
            }

            if ( relative.Length > 0 && !entries.TryAdd( relative, new Entry( entry.EntryType, entry.LinkName, entry.Mode ) ) )
            {
                problems.Add( "Listed twice: " + relative );
            }
        }

        var foreign = entries.Keys.Where( path => !IsTopLevelItem( path.Split( '/' )[0] ) );
        problems.AddRange( foreign.Select( path => "Not part of the /usr tree: " + path ) );

        return entries;
    }

    /// <summary>The entry's path below <paramref name="top"/>, empty for the top directory itself, or null when it is elsewhere.</summary>
    private static string? Relative( string name, string top )
    {
        var path = name.StartsWith( LocalNames.Here, StringComparison.Ordinal ) ? name[LocalNames.Here.Length..] : name;
        path = path.TrimEnd( '/' );

        if ( path == top )
        {
            return "";
        }

        if ( !path.StartsWith( top + "/", StringComparison.Ordinal ) )
        {
            return null;
        }

        var relative = path[(top.Length + 1)..];

        return Normalize( relative ) == relative ? relative : null;
    }

    private static bool IsTopLevelItem( string name ) => name is LocalNames.Bin or LocalNames.Lib or LocalNames.Share;

    private static IEnumerable<string> Required( Dictionary<string, Entry> entries, PackageIdentity identity )
    {
        string[] files =
        [
            $"{LocalNames.Lib}/systemd/user/{identity.Service}",
            $"{LocalNames.Share}/applications/{identity.DesktopFile}",
            $"{LocalNames.Share}/applications/{identity.ConfiguratorDesktopFile}",
            $"{LocalNames.Share}/icons/hicolor/scalable/apps/{identity.Icon}.svg",
            $"{LicenceFolder( identity )}/LICENSE",
            $"{LicenceFolder( identity )}/THIRD-PARTY-NOTICES.md",
            $"{DocumentFolder( identity )}/README.md",
            .. ArchivePaths.Completions( identity ).Select( entry => entry.Destination )
        ];

        string[] executables = [$"{LibraryFolder( identity )}/{identity.Binary}", Companion( identity )];
        var texts = LicenceFolder( identity ) + "/licenses/";

        foreach ( var missing in files.Where( file => entries.GetValueOrDefault( file ) is not { IsRegular: true } ) )
        {
            yield return "Missing file: " + missing;
        }

        foreach ( var missing in executables.Where( file => entries.GetValueOrDefault( file ) is not { IsExecutable: true } ) )
        {
            yield return "Missing executable: " + missing;
        }

        if ( !HasNativeLibrary( entries, identity ) )
        {
            yield return "No native library (*.so) beside " + identity.Binary + " in " + LibraryFolder( identity );
        }

        if ( !entries.Keys.Any( path => path.StartsWith( texts, StringComparison.Ordinal ) ) )
        {
            yield return "Missing the third-party licence texts: " + texts;
        }

        foreach ( var marker in entries.Keys.Where( path => Path.GetFileName( path ) == LocalNames.SourceCheckout ) )
        {
            yield return "A local source-checkout marker: " + marker;
        }
    }

    private static bool HasNativeLibrary( Dictionary<string, Entry> entries, PackageIdentity identity )
    {
        var folder = LibraryFolder( identity );

        return entries.Any( entry => IsNativeLibrary( entry.Key, entry.Value, folder ) );
    }

    private static bool IsNativeLibrary( string path, Entry entry, string folder ) =>
        entry.IsRegular && Path.GetDirectoryName( path ) == folder && path.EndsWith( NativeLibrarySuffix, StringComparison.Ordinal );

    /// <summary>
    /// <c>bin/&lt;binary&gt;</c> leads to the overlay, and <c>bin/&lt;configurator&gt;</c> to the companion under the name the overlay
    /// starts it by, so the standalone Configurator and the one the overlay opens are the same file.
    /// </summary>
    private static IEnumerable<string> Launchers( Dictionary<string, Entry> entries, PackageIdentity identity )
    {
        var overlay = $"{LocalNames.Bin}/{identity.Binary}";
        var executable = $"{LibraryFolder( identity )}/{identity.Binary}";
        var configurator = $"{LocalNames.Bin}/{identity.ConfiguratorBinary}";

        if ( !IsLinkTo( entries, overlay, executable ) )
        {
            yield return overlay + " must be a relative link to " + executable;
        }

        if ( !IsLinkTo( entries, configurator, Companion( identity ) ) )
        {
            yield return configurator + " must be a relative link to " + Companion( identity );
        }
    }

    private static bool IsLinkTo( Dictionary<string, Entry> entries, string link, string target ) =>
        entries.GetValueOrDefault( link )?.Type is TarEntryType.SymbolicLink && Resolve( entries, link ) == target;

    private static IEnumerable<string> Links( Dictionary<string, Entry> entries )
    {
        foreach ( var (path, entry) in entries )
        {
            if ( entry.Type is TarEntryType.HardLink )
            {
                yield return "A hard link: " + path;
            }
            else if ( entry.Type is TarEntryType.SymbolicLink && Resolve( entries, path ) is null )
            {
                yield return "A link that is absolute, leaves the archive or leads nowhere: " + path + " -> " + entry.LinkTarget;
            }
        }
    }

    /// <summary>
    /// Every installed file lies in a folder the identity owns or carries one of its names, and every folder is either a shared parent
    /// that other packages install into too or one of the identity's own, so the release collides with no package: a default-identity
    /// archive cannot hold <c>bin/wayscriber/</c> where Rust Wayscriber installs a file.
    /// </summary>
    private static IEnumerable<string> Ownership( Dictionary<string, Entry> entries, PackageIdentity identity )
    {
        var foreign = Folders( entries )
            .Where( folder => !IsSharedOrOwnedFolder( folder, identity ) );

        foreach ( var folder in foreign )
        {
            yield return "A folder that is neither a shared parent nor the identity's own: " + folder;
        }

        foreach ( var (path, entry) in entries )
        {
            if ( entry.Type is not TarEntryType.Directory && !IsOwned( path, identity ) )
            {
                yield return "Installs a file not named after the identity: " + path;
            }
        }
    }

    /// <summary>
    /// Every folder an extraction creates: the archive's folder entries and every folder above an entry, which tar creates whether the
    /// archive lists it or not.
    /// </summary>
    private static IEnumerable<string> Folders( Dictionary<string, Entry> entries )
    {
        var listed = entries
            .Where( entry => entry.Value.Type is TarEntryType.Directory )
            .Select( entry => entry.Key );

        var implied = entries.Keys.SelectMany( Ancestors );

        return listed
            .Concat( implied )
            .Distinct( StringComparer.Ordinal )
            .Order( StringComparer.Ordinal );
    }

    /// <summary>The folders above a path in the archive, nearest last: <c>a/b/c</c> gives <c>a</c> and <c>a/b</c>.</summary>
    private static IEnumerable<string> Ancestors( string path )
    {
        for ( var slash = path.IndexOf( '/' ); slash >= 0; slash = path.IndexOf( '/', slash + 1 ) )
        {
            yield return path[..slash];
        }
    }

    private static bool IsSharedOrOwnedFolder( string path, PackageIdentity identity )
    {
        string[] owned = [LibraryFolder( identity ), LicenceFolder( identity ), DocumentFolder( identity )];
        if ( SharedFolders.Contains( path ) || IconFolder.IsMatch( path ) )
        {
            return true;
        }

        return owned.Any( folder => path == folder || path.StartsWith( folder + "/", StringComparison.Ordinal ) );
    }

    private static bool IsOwned( string path, PackageIdentity identity )
    {
        string[] folders = [LibraryFolder( identity ) + "/", LicenceFolder( identity ) + "/", DocumentFolder( identity ) + "/"];
        string[] files = [identity.Service, identity.DesktopFile, identity.ConfiguratorDesktopFile];
        var name = Path.GetFileName( path );
        var stem = name.Split( '.' )[0];
        var owner = stem.EndsWith( SymbolicIconSuffix, StringComparison.Ordinal ) ? stem[..^SymbolicIconSuffix.Length] : stem;

        if ( folders.Any( folder => path.StartsWith( folder, StringComparison.Ordinal ) ) )
        {
            return true;
        }

        return identity.OwnedNames.Contains( owner ) || files.Contains( name ) ||
               path == $"{ArchivePaths.ZshCompletions}/_{identity.Binary}";
    }

    /// <summary>The regular file or folder a path leads to through relative links, or null when it is absolute, escapes or is missing.</summary>
    private static string? Resolve( Dictionary<string, Entry> entries, string path )
    {
        var current = path;
        for ( var hop = 0; hop < MaximumLinkHops; hop++ )
        {
            if ( !entries.TryGetValue( current, out var entry ) )
            {
                return null;
            }

            if ( entry.Type is not TarEntryType.SymbolicLink )
            {
                return current;
            }

            if ( entry.LinkTarget.StartsWith( '/' ) )
            {
                return null;
            }

            var next = Normalize( Path.GetDirectoryName( current ) + "/" + entry.LinkTarget );
            if ( next is null )
            {
                return null;
            }

            current = next;
        }

        return null;
    }

    /// <summary>The path with "." and ".." applied, or null when it climbs above the top directory.</summary>
    private static string? Normalize( string path )
    {
        var parts = new List<string>( );
        foreach ( var part in path.Split( '/', StringSplitOptions.RemoveEmptyEntries ) )
        {
            if ( part == LocalNames.Parent && parts.Count == 0 )
            {
                return null;
            }

            if ( part == LocalNames.Parent )
            {
                parts.RemoveAt( parts.Count - 1 );
            }
            else if ( part != LocalNames.Current )
            {
                parts.Add( part );
            }
        }

        return string.Join( '/', parts );
    }

    private static string LibraryFolder( PackageIdentity identity ) => $"{LocalNames.Lib}/{identity.Package}";

    /// <summary>The Configurator companion, at the path the overlay starts it from.</summary>
    private static string Companion( PackageIdentity identity ) =>
        $"{LibraryFolder( identity )}/{ArchivePaths.ConfiguratorFolder}/{NativePublish.ReleaseConfiguratorExecutable}";

    private static string LicenceFolder( PackageIdentity identity ) => $"{LocalNames.Share}/licenses/{identity.Package}";

    private static string DocumentFolder( PackageIdentity identity ) => $"{LocalNames.Share}/doc/{identity.Package}";
}

file static class LocalNames
{
    internal const string Bin = "bin";

    internal const string Current = ".";

    internal const string Here = "./";

    internal const string Lib = "lib";

    internal const string Parent = "..";

    internal const string Share = "share";

    internal const string SourceCheckout = "source-checkout";
}
