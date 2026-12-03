using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The launch check starts the app as a person would, so the app reads and writes a profile under its home. The check names its isolated
/// root and runs only when that home is the root's: started by hand against the owner's home, it refuses.
/// </summary>
internal static class PreviewLaunchCheckOptions
{
    /// <summary>
    /// Accepts <c>--launch-check ROOT</c>, optionally with <c>--software</c>, when <paramref name="home"/> is ROOT's home, is the
    /// <paramref name="profile"/> folder the app reads its profile from, and is a fresh, empty folder of its own rather than a link.
    /// </summary>
    internal static void Validate( string[] args, string home, string profile )
    {
        var root = ReadRoot( args );
        if ( !IsRootsHome( root, home ) || !IsEffectiveProfile( home, profile ) || !IsFreshFolder( home ) )
        {
            throw new ArgumentException( "The launch check runs only in its isolated root: HOME must be ROOT/home, a new empty folder." );
        }
    }

    private static string ReadRoot( string[] args )
    {
        var index = Array.IndexOf( args, MacPreviewProtocol.LaunchCheckOption );
        if ( index < 0 || index + 1 >= args.Length )
        {
            throw new ArgumentException( "The launch check requires its isolated root: --launch-check ROOT." );
        }

        var others = args.Where( ( _, position ) => position != index && position != index + 1 );
        if ( others.Any( arg => arg != MacPreviewProtocol.SoftwareOption ) )
        {
            throw new ArgumentException( "The launch check takes only its root; --software may be added." );
        }

        return Path.GetFullPath( args[index + 1] );
    }

    /// <summary>.NET reads the profile folder from an existing home only; for a missing one it falls back to a relative path.</summary>
    private static bool IsEffectiveProfile( string home, string profile ) => Directory.Exists( home ) && Path.GetFullPath( home ) == profile;

    /// <summary>An empty folder that is not a link cannot be, or lead to, the owner's home with its profile.</summary>
    private static bool IsFreshFolder( string home )
    {
        var folder = new DirectoryInfo( home );

        return folder.LinkTarget is null && !folder.EnumerateFileSystemInfos( ).Any( );
    }

    private static bool IsRootsHome( string root, string home ) =>
        Path.IsPathFullyQualified( home ) && Path.GetFullPath( home ) == Path.Combine( root, MacSmokeProtocol.HomeDirectory );
}
