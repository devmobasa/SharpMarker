using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview.Tests;

internal sealed class PreviewTemporaryDirectory : IDisposable
{
    private const string NamePrefix = "sharpmarker-mac-tests-";

    private const string PersistentTemp = "/var/tmp";

    private const string SystemTemp = "/tmp";

    // Session stores resolve their profile folder. On macOS the temporary folder lies behind the /var link to /private/var.
    internal PreviewTemporaryDirectory( ) : this( Path.Combine( NativeFiles.ResolvePath( Path.GetTempPath( ) ), NewName( ) ) )
    {
    }

    private PreviewTemporaryDirectory( string root )
    {
        Root = root;
        Directory.CreateDirectory( Root );
    }

    internal string Root { get; }

    internal string File( string name ) => Path.Combine( Root, name );

    public void Dispose( ) => Directory.Delete( Root, recursive: true );

    private static string NewName( ) => $"{NamePrefix}{Guid.NewGuid( ):N}";

    internal static PreviewTemporaryDirectory ForExports( ) => ForExports( NewName( ), Path.GetTempPath( ), PersistentTemp, SystemTemp );

    /// <summary>Use the first parent where the preview can save inside the test folder and the test can actually create it.</summary>
    internal static PreviewTemporaryDirectory ForExports( string name, params string[] parents )
    {
        Exception? failure = null;
        foreach ( var parent in parents )
        {
            if ( !Path.IsPathFullyQualified( parent ) || !Directory.Exists( parent ) )
            {
                continue;
            }

            try
            {
                var root = Path.Combine( NativeFiles.ResolvePath( parent ), name );
                if ( !Directory.Exists( root ) && IsKeptForExports( root ) )
                {
                    return new( root );
                }
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                // A shared temporary folder can exist on a read-only mount. Try the next one.
                failure = error;
            }
        }

        var tried = string.Join( ", ", parents );

        throw new IOException( $"No writable test folder keeps exports in place. Tried {tried}. Set TMPDIR to a writable export location.", failure );
    }

    private static bool IsKeptForExports( string folder )
    {
        // The preview redirects Linux paths to Pictures. On Unix the capture file saver also expands environment variables.
        var resolved = PreviewExportService.ResolveDirectory( folder, folder );
        if ( resolved != folder )
        {
            return false;
        }

        return OperatingSystem.IsWindows( ) || ConfigPaths.Expand( resolved ) == folder;
    }
}
