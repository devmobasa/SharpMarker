using SharpMarker.Config;
using SharpMarker.Config.Storage;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>Admission and identity for a Windows preview's configured default drawing file.</summary>
public static class WindowsSessionPath
{
    public static string Resolve( AppPaths paths, string? configured, string? home = null )
    {
        var path = string.IsNullOrWhiteSpace( configured ) ? paths.DefaultSession : ConfigPaths.ExpandText( configured, home, requireHome: true );
        if ( !Path.IsPathFullyQualified( path ) || string.IsNullOrWhiteSpace( Path.GetFileNameWithoutExtension( path ) ) ||
             !string.Equals( Path.GetExtension( path ), ConfigTokens.PathNames.SessionExtension, StringComparison.OrdinalIgnoreCase ) )
        {
            throw new ArgumentException( "Enter a fully qualified .wayscriber file path or clear the setting to use the profile default." );
        }

        // The profile and chosen destination have different permissions. Admit an ordinary local file and its existing parent.
        var resolved = NativeFiles.ResolvePath( path );
        using var parent = NativeFiles.OpenDirectory( Path.GetDirectoryName( resolved )! );
        if ( NativeFiles.Exists( resolved ) && !NativeFiles.IsRegularFile( resolved ) )
        {
            throw new IOException( "Choose a regular .wayscriber file in an existing folder." );
        }

        return SessionStore.ResolvePath( resolved );
    }

    /// <summary>Check an admitted destination without creating it or taking a persistent lease.</summary>
    public static void RequireAvailable( string path, bool checkLiveLease = true )
    {
        NativeFiles.RequireWritableWindowsParent( path );
        var files = new SessionFiles( path );
        if ( ExistsAndLocked( files.WriterLock ) || checkLiveLease && ExistsAndLocked( files.LiveLock ) )
        {
            throw new IOException( "The session file is busy. Close the drawing in the other instance and try again." );
        }

        if ( NativeFiles.Exists( path ) )
        {
            using var file = NativeFiles.OpenRegular( path, writable: true );
        }
    }

    private static bool ExistsAndLocked( string path )
    {
        if ( NativeFiles.Exists( path ) && !NativeFiles.IsRegularFile( path ) )
        {
            throw new IOException( "An invalid session lock file blocks this destination. Choose another session file." );
        }

        return NativeFiles.IsLocked( path );
    }
}
