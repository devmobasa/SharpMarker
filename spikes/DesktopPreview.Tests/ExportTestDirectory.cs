using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>A temporary capture folder and the capture settings that write into it.</summary>
internal sealed class ExportTestDirectory : IDisposable
{
    private readonly PreviewTemporaryDirectory _folder = PreviewTemporaryDirectory.ForExports( );

    internal string Path => _folder.Root;

    internal CaptureConfig Config => new( ) { ScreenshotDirectory = Path, FilenameTemplate = "{page}", CopyToClipboard = false };

    public void Dispose( ) => _folder.Dispose( );
}
