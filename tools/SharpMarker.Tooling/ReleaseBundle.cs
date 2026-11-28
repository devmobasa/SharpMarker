using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static class ReleaseBundle
{
    public const string Manifest = ".wayscriber-files.json";

    public const string Marker = ConfigTokens.ReleasePaths.Marker;

    public static void Record( string root )
    {
        RequireMarked( root );
        File.WriteAllText( Path.Combine( root, Manifest ), Inventory( root ), new UTF8Encoding( false ) );
    }

    public static bool Verify( string root )
    {
        try
        {
            RequireMarked( root );
            if ( !VerifyLocalOverlay( root ) )
            {
                return false;
            }

            var manifest = Path.Combine( root, Manifest );
            var metadata = LinuxFiles.Read( manifest );
            if ( !metadata.Regular || metadata.Bytes > 1024 * 1024 )
            {
                return false;
            }

            using var recorded = JsonDocument.Parse( File.ReadAllText( manifest ) );
            using var actual = JsonDocument.Parse( Inventory( root ) );

            return JsonElement.DeepEquals( recorded.RootElement, actual.RootElement );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or JsonException or ArgumentException )
        {
            return false;
        }
    }

    private static bool VerifyLocalOverlay( string root )
    {
        var resolved = LinuxFiles.Resolve( root );
        if ( !IsLocalRelease( root, resolved ) )
        {
            return true;
        }

        return LinuxFiles.Read( Path.Combine( root, ConfigTokens.ProtocolNames.AppId ) ).Regular;
    }

    private static bool IsLocalRelease( string root, string resolved )
    {
        return ConfigTokens.ReleasePaths.IsLocalReleaseDirectory( root ) || ConfigTokens.ReleasePaths.IsLocalReleaseDirectory( resolved );
    }

    public static void Integration( string root, string launcher )
    {
        var desktop = SharpMarker.Config.IntegrationFiles.DesktopEntry( launcher );
        var service = SharpMarker.Config.IntegrationFiles.Service( launcher );

        var folder = Path.Combine( root, LocalNames.Integration );
        if ( Directory.Exists( folder ) )
        {
            throw new IOException( "Integration directory already exists." );
        }

        Directory.CreateDirectory( folder );
        File.WriteAllText( Path.Combine( folder, ConfigTokens.PathNames.WayscriberDesktop ), desktop );
        File.WriteAllText( Path.Combine( folder, ConfigTokens.PathNames.WayscriberService ), service );
    }

    private static void RequireMarked( string root )
    {
        if ( IsLink( root ) || !Directory.Exists( root ) || !File.Exists( Path.Combine( root, Marker ) ) )
        {
            throw new IOException( "Only marked release directories can be recorded." );
        }
    }

    private static bool IsLink( string path ) => (File.GetAttributes( path ) & FileAttributes.ReparsePoint) != 0;

    private static string Inventory( string root )
    {
        // Python sorted pathlib paths: component lists compare element by element, so "x/a" precedes "x-a" and "x.a".
        var entries = Entries( root )
            .Order( Comparer<string>.Create( ComparePaths ) )
            .ToArray( );

        var files = new List<(string Name, string Hash)>( );
        var directories = new List<string>( );
        foreach ( var entry in entries )
        {
            var path = Path.Combine( root, entry );
            var metadata = LinuxFiles.Read( path );
            if ( metadata.Directory )
            {
                directories.Add( entry );
            }
            else if ( !metadata.Regular )
            {
                throw new IOException( "Release contains a nonregular file." );
            }
            else if ( entry != Manifest )
            {
                using var stream = File.OpenRead( path );
                files.Add( (entry, Convert.ToHexStringLower( SHA256.HashData( stream ) )) );
            }
        }

        var result = new StringBuilder( "{\n  \"schemaVersion\": 1,\n  \"files\": " );
        result.Append( Block( '{', '}', files.Select( file => Quote( file.Name ) + ": " + Quote( file.Hash ) ) ) );
        result.Append( ",\n  \"directories\": " );
        result.Append( Block( '[', ']', directories.Select( Quote ) ) );

        return result
            .Append( "\n}\n" )
            .ToString( );
    }

    /// <summary>Python's two-space indentation, including its compact form for an empty object or list.</summary>
    private static string Block( char open, char close, IEnumerable<string> members )
    {
        var lines = members
            .Select( member => "    " + member )
            .ToArray( );

        if ( lines.Length == 0 )
        {
            return $"{open}{close}";
        }

        return open + "\n" + string.Join( ",\n", lines ) + "\n  " + close;
    }

    private static IEnumerable<string> Entries( string root )
    {
        var pending = new Stack<string>( );
        pending.Push( root );
        while ( pending.TryPop( out var directory ) )
        {
            foreach ( var path in Directory.EnumerateFileSystemEntries( directory ) )
            {
                if ( IsLink( path ) )
                {
                    throw new IOException( "Release contents must not be symlinks." );
                }

                yield return Path
                    .GetRelativePath( root, path )
                    .Replace( Path.DirectorySeparatorChar, '/' );

                if ( Directory.Exists( path ) )
                {
                    pending.Push( path );
                }
            }
        }
    }

    private static int ComparePaths( string? left, string? right )
    {
        var first = left!.Split( '/' );
        var second = right!.Split( '/' );
        for ( var index = 0; index < Math.Min( first.Length, second.Length ); index++ )
        {
            var order = CompareCodePoints( first[index], second[index] );
            if ( order != 0 )
            {
                return order;
            }
        }

        return first.Length.CompareTo( second.Length );
    }

    private static int CompareCodePoints( string left, string right )
    {
        var first = left
            .EnumerateRunes( )
            .Select( rune => rune.Value )
            .ToArray( );

        var second = right
            .EnumerateRunes( )
            .Select( rune => rune.Value )
            .ToArray( );

        for ( var index = 0; index < Math.Min( first.Length, second.Length ); index++ )
        {
            var order = first[index]
                .CompareTo( second[index] );

            if ( order != 0 )
            {
                return order;
            }
        }

        return first.Length.CompareTo( second.Length );
    }

    private static string Quote( string value )
    {
        var result = new StringBuilder( "\"" );
        foreach ( var character in value )
        {
            result.Append( character switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\f' => "\\f",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                < ' ' or > '~' => "\\u" + (( int ) character).ToString( LocalNames.X4, CultureInfo.InvariantCulture ),
                _ => character.ToString( )
            } );
        }

        return result
            .Append( '"' )
            .ToString( );
    }
}

file static class LocalNames
{
    internal const string Integration = "integration";

    internal const string X4 = "x4";
}
