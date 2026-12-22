using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// The one rule for a session's name, whether it names the file, labels the catalogue entry or is the name a saved session carries: at
/// most <see cref="MaximumLength"/> characters, not blank, and no control characters.
/// </summary>
public static class SessionNames
{
    public const int MaximumLength = 64;

    /// <summary>The room a name keeps for the number that tells it from others made in the same second.</summary>
    private const int NumberCharacters = 4;

    /// <summary>A date and time as the names of new sessions and conflict copies give it.</summary>
    public static string Dated( DateTimeOffset time ) => time.ToString( LocalNames.DateAndTime, CultureInfo.InvariantCulture );

    /// <summary>
    /// A path in <paramref name="directory"/> that no session, backup or image folder takes: as much of <paramref name="stem"/> as fits before
    /// <paramref name="suffix"/>, then a number when that name is taken.
    /// </summary>
    public static string FreePath( string directory, string stem, string suffix )
    {
        var name = DocumentNames.Prefix( stem, MaximumLength - suffix.Length - NumberCharacters ) + suffix;
        var path = Path.Combine( directory, name + ConfigTokens.PathNames.SessionExtension );
        for ( var number = 2; IsTaken( path ); number++ )
        {
            path = Path.Combine( directory, $"{name} {number}{ConfigTokens.PathNames.SessionExtension}" );
        }

        return path;
    }

    /// <summary>Whether a session file or its backup is at <paramref name="path"/>.</summary>
    public static bool IsSaved( string path ) => File.Exists( path ) || File.Exists( new SessionFiles( path ).Backup );

    private static bool IsTaken( string path )
    {
        var files = new SessionFiles( path );

        return files.RootOrBackupExists( ) || Directory.Exists( files.AssetFolder( files.DefaultAssetsDir ) );
    }

    public static bool IsValid( [NotNullWhen( true )] string? name ) =>
        !string.IsNullOrWhiteSpace( name ) && name.Length <= MaximumLength && !name.Any( char.IsControl );
}

file static class LocalNames
{
    internal const string DateAndTime = "yyyy-MM-dd HHmmss";
}
