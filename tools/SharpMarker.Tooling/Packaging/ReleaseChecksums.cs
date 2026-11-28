using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

/// <summary>
/// The release's <c>checksums.txt</c> in <c>sha256sum</c> format: one lower-case SHA-256 and one published file name per line. Recipes
/// take their archive checksums from it, never from a hand-typed value.
/// </summary>
public sealed class ReleaseChecksums
{
    private static readonly Regex Line = new( "^([0-9a-f]{64}) [ *]([^/\\s][^/]*)$", RegexOptions.CultureInvariant );

    private readonly Dictionary<string, string> _hashes;

    private ReleaseChecksums( Dictionary<string, string> hashes )
    {
        _hashes = hashes;
    }

    public static ReleaseChecksums Load( string path ) => Parse( File.ReadAllText( path ) );

    public static ReleaseChecksums Parse( string text )
    {
        var hashes = new Dictionary<string, string>( StringComparer.Ordinal );
        var lines = text
            .ReplaceLineEndings( "\n" )
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries );

        foreach ( var line in lines )
        {
            var match = Line.Match( line );
            if ( !match.Success )
            {
                throw new InvalidDataException( "Not a sha256sum line: " + line );
            }

            if ( !hashes.TryAdd( match.Groups[2].Value, match.Groups[1].Value ) )
            {
                throw new InvalidDataException( "A file is listed twice: " + match.Groups[2].Value );
            }
        }

        return new ReleaseChecksums( hashes );
    }

    public static string Hash( string path )
    {
        using var stream = File.OpenRead( path );

        return Convert.ToHexStringLower( SHA256.HashData( stream ) );
    }

    /// <summary>Every listed file name, in name order.</summary>
    public IEnumerable<string> Names => _hashes.Keys.Order( StringComparer.Ordinal );

    public string? Find( string fileName ) => _hashes.GetValueOrDefault( fileName );

    public string Require( string fileName )
    {
        var hash = Find( fileName );
        if ( hash is null )
        {
            throw new InvalidDataException( ReleaseArchive.ChecksumsFile + " does not list " + fileName );
        }

        return hash;
    }
}
