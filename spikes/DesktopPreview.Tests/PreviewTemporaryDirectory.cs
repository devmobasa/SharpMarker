using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview.Tests;

internal sealed class PreviewTemporaryDirectory : IDisposable
{
    internal PreviewTemporaryDirectory( )
    {
        // Session stores resolve their folder as the app resolves its profile, so test paths start resolved too: on macOS the
        // temporary folder lies behind the /var link to /private/var.
        Root = Path.Combine( NativeFiles.ResolvePath( Path.GetTempPath( ) ), "sharpmarker-mac-tests-" + Guid.NewGuid( ).ToString( "N" ) );
        Directory.CreateDirectory( Root );
    }

    internal string Root { get; }

    internal string File( string name ) => Path.Combine( Root, name );

    public void Dispose( ) => Directory.Delete( Root, recursive: true );
}
