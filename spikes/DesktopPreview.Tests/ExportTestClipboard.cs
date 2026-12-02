namespace SharpMarker.DesktopPreview.Tests;

/// <summary>An image clipboard that keeps the last PNG it was given, or refuses it.</summary>
internal sealed class ExportTestClipboard : IPreviewImageClipboard
{
    internal byte[]? Bytes { get; private set; }

    internal bool Fail { get; init; }

    public Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        if ( Fail )
        {
            throw new InvalidOperationException( "Clipboard test failure" );
        }

        Bytes = png.ToArray( );

        return Task.CompletedTask;
    }
}
