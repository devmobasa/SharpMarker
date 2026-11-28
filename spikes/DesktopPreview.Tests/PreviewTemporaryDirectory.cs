namespace SharpMarker.DesktopPreview.Tests;

internal sealed class PreviewTemporaryDirectory : IDisposable
{
    internal PreviewTemporaryDirectory( )
    {
        Root = Path.Combine( Path.GetTempPath( ), "sharpmarker-mac-tests-" + Guid.NewGuid( ).ToString( "N" ) );
        Directory.CreateDirectory( Root );
    }

    internal string Root { get; }

    internal string File( string name ) => Path.Combine( Root, name );

    public void Dispose( ) => Directory.Delete( Root, recursive: true );
}
