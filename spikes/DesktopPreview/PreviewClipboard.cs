using Avalonia.Input.Platform;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewClipboard
{
    Task<string?> ReadAsync( CancellationToken stop = default );

    Task WriteAsync( string text, CancellationToken stop = default );
}

internal sealed class PreviewClipboard( Func<IClipboard?> resolve ) : IPreviewClipboard
{
    public async Task<string?> ReadAsync( CancellationToken stop = default )
    {
        stop.ThrowIfCancellationRequested( );
        var clipboard = Resolve( );

        return await clipboard.TryGetTextAsync( );
    }

    public Task WriteAsync( string text, CancellationToken stop = default )
    {
        stop.ThrowIfCancellationRequested( );

        return Resolve( ).SetTextAsync( text );
    }

    private IClipboard Resolve( )
    {
        var clipboard = resolve( );
        if ( clipboard is null )
        {
            throw new InvalidOperationException( "The text clipboard is unavailable." );
        }

        return clipboard;
    }
}

internal sealed class PreviewClipboardException( WorkerNoticeId notice ) : IOException( notice.ToString( ) )
{
    internal WorkerNoticeId Notice { get; } = notice;
}
