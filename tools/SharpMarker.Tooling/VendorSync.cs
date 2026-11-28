using System.Security.Cryptography;
using System.Text;

namespace SharpMarker.Tooling;

/// <summary>A first-party library kept in its own repository and copied into <c>vendor/</c>: which of its files are copied.</summary>
/// <param name="SourceFolder">The library's project folder in its repository; everything in it except build output is copied.</param>
/// <param name="RootFiles">Files from the repository's root, such as its licence, copied beside the project.</param>
public sealed record VendoredSource( string Name, string SourceFolder, string[] RootFiles )
{
    public const string TesseraCommand = "smtool vendor tessera";

    /// <summary>Tessera, the design system the Configurator's windows are built with.</summary>
    public static readonly VendoredSource Tessera = new( "Tessera", "src/Tessera", ["LICENSE", "NOTICE"] );

    /// <summary>The framework-free values shared by the Configurator and overlay chrome.</summary>
    public static readonly VendoredSource TesseraTokens = new( "Tessera.Tokens", "src/Tessera.Tokens", ["LICENSE", "NOTICE"] );

    public static IReadOnlyList<VendoredSource> TesseraLibraries { get; } = [Tessera, TesseraTokens];

    /// <summary>Where the copy lives under the repository at <paramref name="root"/>.</summary>
    public string Folder( string root ) => Path.Combine( root, LocalNames.Vendor, Name );
}

/// <summary>
/// Copies a vendored library from its checkout and checks the copy. Besides the library's files, the copy holds a manifest of their
/// SHA-256 hashes headed by the checkout's commit, and a README this repository writes. A file that no longer matches the manifest
/// was edited here, which the vendored-source rule forbids: change the library's own repository and copy it again.
/// </summary>
public static class VendorSync
{
    public const string Manifest = "MANIFEST.sha256";

    public const string Readme = "README.md";

    /// <summary>Syncs both Tessera libraries and their distributed licences as one command.</summary>
    public static async Task<int> Tessera( string source, string root, bool check, CancellationToken cancellation = default )
    {
        // Validate the complete source before replacing either copy.
        foreach ( var library in VendoredSource.TesseraLibraries )
        {
            SourceFiles( library, source );
        }

        var result = 0;
        foreach ( var library in VendoredSource.TesseraLibraries )
        {
            result |= await Run( library, source, root, check, cancellation )
                .ConfigureAwait( false );

            foreach ( var name in library.RootFiles )
            {
                var suffix = name == LocalNames.License ? LocalNames.Mit : name;
                var target = Path.Combine( root, LocalNames.Licenses, library.Name + "-" + suffix + LocalNames.TextExtension );
                var original = Path.Combine( source, name );
                if ( check )
                {
                    if ( !IsSameFile( target, original ) )
                    {
                        Console.WriteLine( "DIFFERS " + Path.GetRelativePath( root, target ) );
                        result = 1;
                    }
                }
                else
                {
                    Directory.CreateDirectory( Path.GetDirectoryName( target )! );
                    File.Copy( original, target, overwrite: true );
                }
            }
        }

        return result;
    }

    /// <summary>Copies the library, or with <paramref name="check"/> only compares the copy with the checkout, and reports the result.</summary>
    public static async Task<int> Run( VendoredSource library, string source, string root, bool check, CancellationToken cancellation = default )
    {
        ArgumentNullException.ThrowIfNull( library );

        if ( check )
        {
            var differences = Differences( library, source, root );
            foreach ( var difference in differences )
            {
                Console.WriteLine( "DIFFERS " + difference );
            }

            Console.WriteLine( differences.Count == 0 ? "PASS " + library.Name + " matches its checkout" : "FAIL " + library.Name + " differs" );

            return differences.Count == 0 ? 0 : 1;
        }

        var copied = await Copy( library, source, root, cancellation )
            .ConfigureAwait( false );

        Console.WriteLine( $"Copied {copied.Count} files of {library.Name} into {Path.GetRelativePath( root, library.Folder( root ) )}" );

        return 0;
    }

    /// <summary>
    /// Replaces the copy with the checkout's files, removes files the checkout no longer has, and writes the manifest.
    /// Returns the copied files' paths, relative to the copy.
    /// </summary>
    public static async Task<IReadOnlyList<string>> Copy( VendoredSource library, string source, string root, CancellationToken cancellation = default )
    {
        ArgumentNullException.ThrowIfNull( library );

        var files = SourceFiles( library, source );
        var folder = library.Folder( root );
        Directory.CreateDirectory( folder );
        RemoveStale( folder, files.Keys );

        foreach ( var (relative, path) in files )
        {
            var target = Path.Combine( folder, relative );
            Directory.CreateDirectory( Path.GetDirectoryName( target )! );
            File.Copy( path, target, overwrite: true );
        }

        var origin = await Origin( library, source, cancellation )
            .ConfigureAwait( false );

        await File
            .WriteAllTextAsync( Path.Combine( folder, Manifest ), ManifestText( library, folder, files.Keys, origin ), cancellation )
            .ConfigureAwait( false );

        return files.Keys.ToArray( );
    }

    /// <summary>The copy's paths that are missing, extra or different from the checkout at <paramref name="source"/>.</summary>
    public static IReadOnlyList<string> Differences( VendoredSource library, string source, string root )
    {
        ArgumentNullException.ThrowIfNull( library );

        var files = SourceFiles( library, source );
        var folder = library.Folder( root );
        var copied = CopiedFiles( folder );
        var differences = new SortedSet<string>( StringComparer.Ordinal );
        foreach ( var (relative, path) in files )
        {
            var target = Path.Combine( folder, relative );
            if ( !IsSameFile( target, path ) )
            {
                differences.Add( relative );
            }
        }

        differences.UnionWith( copied.Where( relative => !files.ContainsKey( relative ) ) );

        return differences.ToArray( );
    }

    /// <summary>The copy's paths whose content no longer matches the manifest, that it lists but are gone, or that it does not list.</summary>
    public static IReadOnlyList<string> Edits( VendoredSource library, string root )
    {
        ArgumentNullException.ThrowIfNull( library );

        var folder = library.Folder( root );
        var listed = ReadManifest( Path.Combine( folder, Manifest ) );
        var edits = new SortedSet<string>( StringComparer.Ordinal );
        foreach ( var (relative, hash) in listed )
        {
            var path = Path.Combine( folder, relative );
            if ( !File.Exists( path ) || Hash( path ) != hash )
            {
                edits.Add( relative );
            }
        }

        edits.UnionWith( CopiedFiles( folder ).Where( relative => !listed.ContainsKey( relative ) ) );

        return edits.ToArray( );
    }

    /// <summary>The checkout's files by their path in the copy: the project folder without build output, then the root files.</summary>
    private static SortedDictionary<string, string> SourceFiles( VendoredSource library, string source )
    {
        var project = Path.Combine( source, library.SourceFolder );
        if ( !Directory.Exists( project ) )
        {
            throw new ArgumentException( $"{library.Name} not found: {project} does not exist." );
        }

        var files = new SortedDictionary<string, string>( StringComparer.Ordinal );
        foreach ( var path in Directory.EnumerateFiles( project, LocalNames.AllFiles, SearchOption.AllDirectories ) )
        {
            var relative = Relative( project, path );
            if ( !IsBuildOutput( relative ) )
            {
                files.Add( relative, path );
            }
        }

        foreach ( var name in library.RootFiles )
        {
            files.Add( name, Path.Combine( source, name ) );
        }

        return files;
    }

    /// <summary>Every file of the copy except the README and manifest this repository owns.</summary>
    private static IEnumerable<string> CopiedFiles( string folder )
    {
        if ( !Directory.Exists( folder ) )
        {
            return [];
        }

        return Directory
            .EnumerateFiles( folder, LocalNames.AllFiles, SearchOption.AllDirectories )
            .Select( path => Relative( folder, path ) )
            .Where( relative => relative is not (Readme or Manifest) && !IsBuildOutput( relative ) );
    }

    private static void RemoveStale( string folder, IEnumerable<string> kept )
    {
        var keep = kept.ToHashSet( StringComparer.Ordinal );
        foreach ( var relative in CopiedFiles( folder ).ToArray( ) )
        {
            if ( !keep.Contains( relative ) )
            {
                File.Delete( Path.Combine( folder, relative ) );
            }
        }
    }

    private static string ManifestText( VendoredSource library, string folder, IEnumerable<string> files, string origin )
    {
        var text = new StringBuilder( $"# {library.Name}, copied by `{VendoredSource.TesseraCommand}` from {origin}\n" );
        foreach ( var relative in files )
        {
            text.Append( $"{Hash( Path.Combine( folder, relative ) )}{LocalNames.Separator}{relative}\n" );
        }

        return text.ToString( );
    }

    private static Dictionary<string, string> ReadManifest( string path )
    {
        var listed = new Dictionary<string, string>( StringComparer.Ordinal );
        if ( !File.Exists( path ) )
        {
            return listed;
        }

        foreach ( var line in File.ReadAllLines( path ) )
        {
            var parts = line.Split( LocalNames.Separator, 2 );
            if ( line.StartsWith( '#' ) || parts.Length != 2 )
            {
                continue;
            }

            listed[parts[1]] = parts[0];
        }

        return listed;
    }

    /// <summary>The checkout's commit and whether the copied files have uncommitted changes, as far as git can tell.</summary>
    private static async Task<string> Origin( VendoredSource library, string source, CancellationToken cancellation )
    {
        var commit = await ToolProcess
            .Run( LocalNames.Git, ["-C", source, "rev-parse", "--verify", "HEAD"], cancellation: cancellation )
            .ConfigureAwait( false );

        if ( commit.ExitCode != 0 )
        {
            return "a checkout without commits";
        }

        string[] paths = [library.SourceFolder, .. library.RootFiles];
        var status = await ToolProcess
            .Run( LocalNames.Git, ["-C", source, "status", "--porcelain", "--", .. paths], cancellation: cancellation )
            .ConfigureAwait( false );

        var changes = status.Output.Trim( ).Length == 0 ? "" : " with uncommitted changes";

        return "commit " + commit.Output.Trim( ) + changes;
    }

    private static bool IsSameFile( string copy, string original ) =>
        File.Exists( copy ) && File
            .ReadAllBytes( copy )
            .AsSpan( )
            .SequenceEqual( File.ReadAllBytes( original ) );

    private static string Hash( string path ) => Convert
        .ToHexString( SHA256.HashData( File.ReadAllBytes( path ) ) )
        .ToLowerInvariant( );

    private static string Relative( string folder, string path ) => Path
        .GetRelativePath( folder, path )
        .Replace( '\\', '/' );

    private static bool IsBuildOutput( string relative ) => relative.Split( '/' )[0] is LocalNames.Bin or LocalNames.Obj;
}

file static class LocalNames
{
    internal const string License = "LICENSE";

    internal const string Licenses = "licenses";

    internal const string Mit = "MIT";

    internal const string TextExtension = ".txt";

    internal const string AllFiles = "*";

    internal const string Bin = "bin";

    internal const string Git = "git";

    internal const string Obj = "obj";

    /// <summary>Between a hash and its path in the manifest, as <c>sha256sum</c> writes it.</summary>
    internal const string Separator = "  ";

    internal const string Vendor = "vendor";
}
