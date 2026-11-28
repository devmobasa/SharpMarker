using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>A versioned symbol set an ELF file needs from a library, such as <c>GLIBC_2.34</c> from <c>libc.so.6</c>.</summary>
public sealed record VersionNeed( string Library, string Version );

/// <summary>
/// What one ELF file needs from the system, as <c>readelf --dynamic --version-info</c> shows it: its <c>NEEDED</c> libraries and the
/// symbol versions it requires of them. Libraries it loads with dlopen do not appear here.
/// </summary>
public sealed record ElfNeeds( IReadOnlyList<string> Libraries, IReadOnlyList<VersionNeed> Versions )
{
    public const string ReadElf = "readelf";

    private const string VersionNeedsHeader = "Version needs section";

    private const string SectionHeader = " section ";

    private static readonly byte[] Magic = [0x7f, ( byte ) 'E', ( byte ) 'L', ( byte ) 'F'];

    private static readonly Regex Needed = new( "\\(NEEDED\\)\\s+Shared library: \\[([^\\]]+)\\]", RegexOptions.CultureInvariant );

    private static readonly Regex NeedFile = new( "File: (\\S+)", RegexOptions.CultureInvariant );

    private static readonly Regex NeedName = new( "Name: (\\S+)", RegexOptions.CultureInvariant );

    /// <summary>Every ELF file below <paramref name="folder"/>, keyed by its path relative to the folder, with what it needs.</summary>
    public static async Task<IReadOnlyDictionary<string, ElfNeeds>> Scan( string folder )
    {
        var files = Directory
            .EnumerateFiles( folder, "*", SearchOption.AllDirectories )
            .Where( path => new FileInfo( path ).LinkTarget is null && IsElf( path ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        var needs = new SortedDictionary<string, ElfNeeds>( StringComparer.Ordinal );
        foreach ( var file in files )
        {
            needs[Path.GetRelativePath( folder, file )] = await Read( file )
                .ConfigureAwait( false );
        }

        return needs;
    }

    public static bool IsElf( string path )
    {
        Span<byte> header = stackalloc byte[4];
        using var stream = File.OpenRead( path );

        return stream.ReadAtLeast( header, header.Length, throwOnEndOfStream: false ) == header.Length && header.SequenceEqual( Magic );
    }

    public static async Task<ElfNeeds> Read( string file )
    {
        var result = await ToolProcess
            .Run( ReadElf, ["--dynamic", "--version-info", "--wide", file] )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( $"readelf could not read {file}: {result.Error.Trim( )}" );
        }

        return Parse( result.Output );
    }

    /// <summary>Reads the <c>NEEDED</c> entries of the dynamic section and the file and version lines of <c>.gnu.version_r</c>.</summary>
    public static ElfNeeds Parse( string output )
    {
        var libraries = new List<string>( );
        var versions = new List<VersionNeed>( );
        var inNeeds = false;
        string? library = null;
        foreach ( var line in output.Split( '\n' ) )
        {
            if ( line.Contains( SectionHeader, StringComparison.Ordinal ) )
            {
                inNeeds = line.StartsWith( VersionNeedsHeader, StringComparison.Ordinal );
            }

            if ( Needed.Match( line ) is { Success: true } needed )
            {
                libraries.Add( needed.Groups[1].Value );
            }
            else if ( inNeeds && NeedFile.Match( line ) is { Success: true } file )
            {
                library = file.Groups[1].Value;
            }
            else if ( inNeeds && library is not null && NeedName.Match( line ) is { Success: true } name )
            {
                versions.Add( new VersionNeed( library, name.Groups[1].Value ) );
            }
        }

        return new ElfNeeds( libraries, versions );
    }

    /// <summary>
    /// The highest numbered version with <paramref name="prefix"/> any of the files needs, such as <c>2.34</c> for <c>GLIBC_</c>; named
    /// versions such as <c>GLIBC_PRIVATE</c> do not count.
    /// </summary>
    public static Version? Highest( IEnumerable<ElfNeeds> files, string prefix ) => files
        .SelectMany( file => file.Versions )
        .Where( need => need.Version.StartsWith( prefix, StringComparison.Ordinal ) )
        .Select( need => Version.TryParse( need.Version[prefix.Length..], out var number ) ? number : null )
        .Max( );
}
