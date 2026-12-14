using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview.Tests;

internal sealed class PreviewTemporaryDirectory : IDisposable
{
    internal PreviewTemporaryDirectory( )
    {
        // Session stores resolve their folder as the app resolves its profile, so test paths start resolved too: on macOS the
        // temporary folder lies behind the /var link to /private/var.
        Root = Path.Combine( NativeFiles.ResolvePath( Path.GetTempPath( ) ), "sharpmarker-mac-tests-" + Guid.NewGuid( ).ToString( "N" ) );
        ThrowIfExportsLeave( Root );
        Directory.CreateDirectory( Root );
    }

    internal string Root { get; }

    internal string File( string name ) => Path.Combine( Root, name );

    public void Dispose( ) => Directory.Delete( Root, recursive: true );

    /// <summary>Refuses a test folder that the preview would not save exports into.</summary>
    /// <remarks>
    /// The preview reads a capture folder under a Linux root (/home, /root, /run, /mnt or /media) as a setting brought from Linux and saves
    /// to ~/Pictures/wayscriber instead. A temporary folder there would send test files into the real Pictures folder.
    /// </remarks>
    internal static void ThrowIfExportsLeave( string folder )
    {
        if ( IsKeptForExports( folder ) )
        {
            return;
        }

        var roots = string.Join( ", ", PreviewExportNames.LinuxRoots );
        var message = $"Exports to {folder} would go to ~/Pictures: the preview reads paths under {roots} as Linux paths. Set TMPDIR outside them.";

        throw new InvalidOperationException( message );
    }

    // A folder the preview accepts comes back unchanged; any other falls back to Pictures under the home it is given.
    private static bool IsKeptForExports( string folder ) => PreviewExportService.ResolveDirectory( folder, folder ) == Path.GetFullPath( folder );
}
