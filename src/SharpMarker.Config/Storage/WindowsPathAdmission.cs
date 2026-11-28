namespace SharpMarker.Config.Storage;

/// <summary>
/// The paths Windows storage admits: a full path on a fixed local NTFS drive whose every name is ordinary, with no device name,
/// alternate data stream, or trailing dot or space that Windows would trim.
/// </summary>
internal static class WindowsPathAdmission
{
    internal static string PathOnLocalDisk( string path )
    {
        var full = Path.GetFullPath( path );
        var root = Path.GetPathRoot( full )!;
        if ( root.Length != 3 || root[1] != ':' || full.AsSpan( 2 ).Contains( ':' ) ||
             full[3..].Split( Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries ).Any( part => !IsOrdinaryName( part ) ) )
        {
            throw new IOException( "This path must be an ordinary path on a local drive." );
        }

        var drive = new DriveInfo( root );
        RequireLocalNtfs( drive.DriveType, ( ) => drive.DriveFormat );

        return full;
    }

    /// <summary>Refuses a drive that is not a fixed NTFS volume. The format is read only for a fixed drive, which always has one.</summary>
    internal static void RequireLocalNtfs( DriveType type, Func<string> format )
    {
        if ( type != DriveType.Fixed || !string.Equals( format( ), "NTFS", StringComparison.OrdinalIgnoreCase ) )
        {
            throw new IOException( "This path must be on a local NTFS drive." );
        }
    }

    private static bool IsOrdinaryName( string name )
    {
        if ( name.EndsWith( '.' ) || name.EndsWith( ' ' ) || name.IndexOfAny( Path.GetInvalidFileNameChars( ) ) >= 0 )
        {
            return false;
        }

        var dot = name.IndexOf( '.' );
        var stem = (dot >= 0 ? name[..dot] : name).TrimEnd( ' ' ).ToUpperInvariant( );
        var numberedDevice = stem.Length == 4 && (stem.StartsWith( "COM", StringComparison.Ordinal ) || stem.StartsWith( "LPT", StringComparison.Ordinal )) &&
                             (stem[3] is >= '1' and <= '9' or '¹' or '²' or '³');

        return !numberedDevice && stem is not ("CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$");
    }
}
