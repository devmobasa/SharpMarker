using System.Globalization;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>Instance-local clipboard for uncomposed sessions and controls; never resolves an OS service.</summary>
internal sealed class PreviewMemoryClipboard : IPreviewClipboard, IPreviewImageClipboard, IPreviewShapeClipboard
{
    private readonly object _gate = new( );

    private PreviewClipboardData? _data;

    private string? _text;

    private long _revision;

    public Task<string?> ReadAsync( CancellationToken stop = default )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            return Task.FromResult( _text );
        }
    }

    public Task WriteAsync( string text, CancellationToken stop = default )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            _text = text;
            _data = null;
            _revision++;
        }

        return Task.CompletedTask;
    }

    public Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            Publish( PreviewClipboardTypes.Png, png.Span );
        }

        return Task.CompletedTask;
    }

    public Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            PreviewClipboardData? data = null;
            if ( _data is { } stored && types.Contains( stored.Type ) )
            {
                data = stored with { Bytes = stored.Bytes.ToArray( ) };
            }

            return Task.FromResult( data );
        }
    }

    public Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            Publish( data.Type, data.Bytes );
        }

        return Task.FromResult( true );
    }

    public Task<string?> FingerprintAsync( CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            return Task.FromResult<string?>( _revision.ToString( CultureInfo.InvariantCulture ) );
        }
    }

    public Task<ClipboardFileResult> WriteIfUnchangedAsync( PreviewClipboardData data, string before, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        lock ( _gate )
        {
            if ( _revision.ToString( CultureInfo.InvariantCulture ) != before )
            {
                return Task.FromResult( ClipboardFileResult.LeftAlone );
            }

            Publish( data.Type, data.Bytes );

            return Task.FromResult( ClipboardFileResult.Copied );
        }
    }

    private void Publish( string type, ReadOnlySpan<byte> bytes )
    {
        _data = new( type, bytes.ToArray( ) );
        _text = null;
        _revision++;
    }
}
