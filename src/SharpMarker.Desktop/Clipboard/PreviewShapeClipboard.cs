using System.Collections.Immutable;
using SharpMarker.Hosting;
using SharpMarker.Interaction;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.Desktop;

internal sealed record PreviewClipboardData( string Type, byte[] Bytes );

internal interface IPreviewShapeClipboard
{
    Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop );

    Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop );

    Task<string?> FingerprintAsync( CancellationToken stop );

    /// <summary>
    /// Converts an image this transport handed over as TIFF to PNG; the session calls it on a worker. By default it throws
    /// <see cref="InvalidDataException"/>; a transport that can convert TIFF overrides it.
    /// </summary>
    byte[] ConvertTiffToPng( ReadOnlyMemory<byte> tiff )
    {
        throw new InvalidDataException( "This clipboard does not convert TIFF images." );
    }

    /// <summary>Native transports override this to compare and publish in one owner-thread dispatch.</summary>
    async Task<ClipboardFileResult> WriteIfUnchangedAsync( PreviewClipboardData data, string before, CancellationToken stop )
    {
        var current = await FingerprintAsync( stop );
        if ( current != before )
        {
            return ClipboardFileResult.LeftAlone;
        }

        var written = await WriteAsync( data, stop );

        return written ? ClipboardFileResult.Copied : ClipboardFileResult.Failed;
    }
}

/// <summary>Editable shapes take precedence; failed publication falls back only while the observed clipboard is unchanged.</summary>
internal sealed class PreviewShapeClipboard( IPreviewShapeClipboard transport, ImageDecodeSlot codec )
{
    private readonly SemaphoreSlim _gate = new( 1, 1 );

    private (ShapeClipboardContent Content, string? Fingerprint)? _fallback;

    internal async Task<bool> CopyAsync( ShapeClipboardContent content, CancellationToken stop )
    {
        await _gate.WaitAsync( stop );
        try
        {
            var bytes = await Task.Run( ( ) => codec.Run( stop, ( ) => ShapeClipboardCodec.Encode( content, stop ) ), stop );
            var published = await transport.WriteAsync( new( ShapeClipboardCodec.Mime, bytes ), stop );
            _fallback = null;
            if ( !published )
            {
                _fallback = (content, await transport.FingerprintAsync( stop ));
            }

            return published;
        }
        finally
        {
            _gate.Release( );
        }
    }

    internal async Task<(ShapeClipboardContent? Shapes, PreviewClipboardData? Image)> ReadAsync( CancellationToken stop )
    {
        await _gate.WaitAsync( stop );
        try
        {
            var read = await transport.ReadAsync( PreviewClipboardTypes.Paste, stop );
            if ( read is not null && ShapeClipboardCodec.IsShapesMime( read.Type ) )
            {
                var decoded = await Task.Run( ( ) => codec.Run( stop, ( ) => ShapeClipboardCodec.Decode( read.Bytes, stop ) ), stop );
                if ( decoded.Value is null )
                {
                    var notice = decoded.Failure is FixedWorkerNotice failure ? failure.Kind : WorkerNoticeId.ShapeClipboardDamaged;
                    throw new PreviewClipboardException( notice );
                }

                return (decoded.Value, null);
            }

            if ( _fallback is { Fingerprint: not null } local && local.Fingerprint == await transport.FingerprintAsync( stop ) )
            {
                return (local.Content, null);
            }

            return (null, read);
        }
        finally
        {
            _gate.Release( );
        }
    }
}

internal static class PreviewClipboardTypes
{
    internal const string Png = "image/png";

    internal const string Jpeg = "image/jpeg";

    internal const string Tiff = "image/tiff";

    internal const string FileUrl = "public.file-url";

    internal static readonly ImmutableArray<string> Images = [Png, Jpeg, Tiff, FileUrl];

    internal static readonly ImmutableArray<string> Paste = [ShapeClipboardCodec.Mime, .. Images];
}
