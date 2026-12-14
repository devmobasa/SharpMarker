using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>A temporary capture folder and the capture settings that write into it.</summary>
internal sealed class ExportTestDirectory : IDisposable
{
    internal string Path { get; } = System.IO.Path.Combine( System.IO.Path.GetTempPath( ), "sharpmarker-a1-" + Guid.NewGuid( ) );

    internal CaptureConfig Config => new( ) { ScreenshotDirectory = Path, FilenameTemplate = "{page}", CopyToClipboard = false };

    internal ExportTestDirectory( )
    {
        PreviewTemporaryDirectory.ThrowIfExportsLeave( Path );
        Directory.CreateDirectory( Path );
    }

    public void Dispose( ) => Directory.Delete( Path, recursive: true );
}
