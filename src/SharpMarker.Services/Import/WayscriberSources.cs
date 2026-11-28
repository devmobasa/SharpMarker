using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Import;

/// <summary>Only Wayscriber's documented roots and catalogued named files, never a recursive home-directory search.</summary>
public static class WayscriberSources
{
    private const string ApplicationDirectory = "wayscriber";

    private const string ConfigurationFile = "config.toml";

    private const string CatalogueFile = "sessions.json";

    public static IReadOnlyList<string> Discover( string home, string? configHome, string? dataHome )
    {
        var config = ConfigFile( home, configHome );
        try
        {
            var toml = File.Exists( config ) ? Encoding.UTF8.GetString( WayscriberImport.Read( config, StorageLimits.ConfigBytes ) ) : null;

            return Directories( home, configHome, dataHome, toml );
        }
        catch ( Exception error ) when ( WayscriberImport.IsSourceFailure( error ) )
        {
            // Run reports the invalid config; drawings in the default roots can still be imported.
            return Directories( home, configHome, dataHome, null );
        }
    }

    public static string ConfigFile( string home, string? configHome ) => Path.Combine( Xdg( home, configHome, ".config" ),
        ApplicationDirectory, ConfigurationFile );

    public static IReadOnlyList<string> Directories( string home, string? configHome, string? dataHome, string? toml )
    {
        var config = Path.GetDirectoryName( ConfigFile( home, configHome ) )!;
        var directories = new List<string> { config, Path.Combine( Xdg( home, dataHome, ".local/share" ), ApplicationDirectory ) };
        if ( toml is not null )
        {
            var settings = WayscriberSettings.SessionLocations( toml );
            if ( settings.GetValueOrDefault( "session.storage" ) == "custom" &&
                 settings.TryGetValue( "session.custom_directory", out var custom ) )
            {
                // Written with or without a trailing separator, it is the folder the import compares and resolves.
                directories.Add( Path.TrimEndingDirectorySeparator( ConfigPaths.Expand( custom, home, requireHome: true ) ) );
            }
        }

        return directories.Distinct( StringComparer.Ordinal ).ToArray( );
    }

    private static string Xdg( string home, string? value, string fallback ) =>
        !string.IsNullOrWhiteSpace( value ) && Path.IsPathRooted( value ) ? value : Path.Combine( home, fallback );

    internal static IEnumerable<string> Sessions( IEnumerable<string> directories, ImmutableArray<ImportEntry>.Builder entries )
    {
        var paths = new SortedSet<string>( StringComparer.Ordinal );
        foreach ( var directory in directories )
        {
            if ( !Directory.Exists( directory ) )
            {
                continue;
            }

            try
            {
                using var ownedDirectory = NativeFiles.OpenDirectory( directory );
                if ( !NativeFiles.IsDirectory( directory ) || NativeFiles.ResolvePath( directory ) != Path.GetFullPath( directory ) )
                {
                    throw new IOException( );
                }

                foreach ( var path in Directory.EnumerateFiles( directory ) )
                {
                    if ( IsSession( path ) )
                    {
                        paths.Add( path );
                    }
                }

                ReadCatalogue( Path.Combine( directory, CatalogueFile ), paths, entries );
            }
            catch ( Exception error ) when ( WayscriberImport.IsSourceFailure( error ) )
            {
                entries.Add( WayscriberImport.Failure( directory, error, ImportArea.Sessions ) );
            }
        }

        return paths;
    }

    private static void ReadCatalogue( string path, SortedSet<string> paths, ImmutableArray<ImportEntry>.Builder entries )
    {
        try
        {
            if ( WayscriberImport.IsMissing( path ) )
            {
                return;
            }

            using var json = JsonDocument.Parse( WayscriberImport.Read( path, StorageLimits.JournalBytes ) );
            foreach ( var entry in json.RootElement.GetProperty( "sessions" ).EnumerateArray( ) )
            {
                var named = entry.GetProperty( "path" ).GetString( );
                if ( named is not null && Path.IsPathRooted( named ) && IsSession( named ) )
                {
                    AddCatalogued( named, paths, entries );
                }
            }
        }
        catch ( Exception error ) when ( WayscriberImport.IsSourceFailure( error ) )
        {
            entries.Add( WayscriberImport.Failure( path, error, ImportArea.Sessions ) );
        }
    }

    private static void AddCatalogued( string path, SortedSet<string> paths, ImmutableArray<ImportEntry>.Builder entries )
    {
        try
        {
            if ( WayscriberImport.IsMissing( path ) )
            {
                entries.Add( new( path, null, ImportDisposition.Missing ) { Area = ImportArea.Sessions } );

                return;
            }

            paths.Add( path );
        }
        catch ( Exception error ) when ( WayscriberImport.IsSourceFailure( error ) )
        {
            entries.Add( WayscriberImport.Failure( path, error, ImportArea.Sessions ) );
        }
    }

    /// <summary>True when a file of this name in a source folder is read: a session or the catalogue.</summary>
    internal static bool IsReadInFolder( string path ) => IsSession( path ) || Path.GetFileName( path ) == CatalogueFile;

    private static bool IsSession( string path )
    {
        var name = Path.GetFileName( path );

        return name.EndsWith( ".wayscriber-session", StringComparison.Ordinal ) ||
               name.StartsWith( "session-", StringComparison.Ordinal ) &&
               (name.EndsWith( ".json", StringComparison.Ordinal ) || name.EndsWith( ".json.gz", StringComparison.Ordinal ));
    }
}
