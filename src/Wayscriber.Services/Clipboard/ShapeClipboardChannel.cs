using Wayscriber.Foundation;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Processes;
using DomainTokens = global::Wayscriber.Domain;

namespace Wayscriber.Services.Clipboard;

public sealed record PasteRead( ShapeClipboardContent? Shapes, ClipboardContent? Other, WorkerNotice? Failure );

/// <summary>
/// One process-local fallback, tied to what a look at the clipboard found after a failed publication. It serves only while a new look finds
/// the same, and never after a look that failed, so an old copy cannot replace something newer from another application.
/// </summary>
public sealed class ShapeClipboardChannel(
    ClipboardService clipboard,
    Func<byte[], CancellationToken, ShapeClipboardRead>? decode = null,
    Func<ShapeClipboardContent, CancellationToken, byte[]>? encode = null )
{
    private sealed record Local( ShapeClipboardContent Content, ClipboardObservation? Observed, bool Published );

    private Local? _local;

    private readonly SemaphoreSlim _gate = new( 1, 1 );

    /// <summary>Test observation after a copy queues on the occupied semaphore; must not block.</summary>
    internal Action? CopyWaiting { get; init; }

    /// <summary>A successful replacement retires the shape fallback before another copy or paste can enter.</summary>
    public async Task<ProcessResult> ReplaceAsync( ReadOnlyMemory<byte> bytes, string mime, CancellationToken stop )
    {
        await _gate
            .WaitAsync( stop )
            .ConfigureAwait( false );

        try
        {
            var result = await clipboard
                .WriteAsync( bytes, mime, stop )
                .ConfigureAwait( false );

            if ( result.Success )
            {
                _local = null;
            }

            return result;
        }
        finally
        {
            _gate.Release( );
        }
    }

    public async Task<bool> CopyAsync( ShapeClipboardContent content, CancellationToken stop )
    {
        var result = await CopyDetailedAsync( content, stop )
            .ConfigureAwait( false );

        return result.Success;
    }

    public async Task<ProcessResult> CopyDetailedAsync( ShapeClipboardContent content, CancellationToken stop )
    {
        var admission = _gate.WaitAsync( stop );
        if ( !admission.IsCompleted )
        {
            CopyWaiting?.Invoke( );
        }

        await admission.ConfigureAwait( false );

        try
        {
            return await CopyCore( content, stop )
                .ConfigureAwait( false );
        }
        finally
        {
            _gate.Release( );
        }
    }

    private async Task<ProcessResult> CopyCore( ShapeClipboardContent content, CancellationToken stop )
    {
        var bytes = encode is null ? ShapeClipboardCodec.Encode( content, stop ) : encode( content, stop );
        var published = await clipboard
            .WriteAsync( bytes, ShapeClipboardCodec.Mime, stop )
            .ConfigureAwait( false );

        var observed = published.Success
            ? null
            : await clipboard
                .ObserveAsync( stop )
                .ConfigureAwait( false );

        _local = new( content, observed, published.Success );

        return published;
    }

    public async Task<PasteRead> ReadAsync( CancellationToken stop, bool textOnly = false )
    {
        await _gate
            .WaitAsync( stop )
            .ConfigureAwait( false );

        try
        {
            return await ReadCore( stop, textOnly )
                .ConfigureAwait( false );
        }
        finally
        {
            _gate.Release( );
        }
    }

    private async Task<PasteRead> ReadCore( CancellationToken stop, bool textOnly )
    {
        using var budget = Deadline.Start( ClipboardService.ReadBudget, clipboard.Time, stop );
        stop = budget.Token;
        string[] preferred =
        [
            ShapeClipboardCodec.Mime,
            DomainTokens.ProtocolNames.ImagePng,
            DomainTokens.ProtocolNames.ImageJpeg,
            ProtocolNames.TextUriList,
            DomainTokens.ProtocolNames.TextPlainUtf8,
            DomainTokens.ProtocolNames.TextPlain
        ];
        if ( textOnly )
        {
            preferred = [DomainTokens.ProtocolNames.TextPlainUtf8, DomainTokens.ProtocolNames.TextPlain];
        }

        var delivered = await clipboard
            .ReadDetailedAsync( preferred, stop )
            .ConfigureAwait( false );

        stop.ThrowIfCancellationRequested( );
        var read = delivered.Value;
        var local = _local;
        if ( read is not null && ShapeClipboardCodec.IsShapesMime( read.Mime ) )
        {
            if ( decode is null &&
                 local is { Published: true } &&
                 ShapeClipboardCodec.TryReadIdentity( read.Bytes, out var instance, out var generation ) &&
                 local.Content.Instance == instance &&
                 local.Content.Generation == generation )
            {
                return new( local.Content, null, null );
            }

            var decoded = decode is null ? ShapeClipboardCodec.Decode( read.Bytes, stop ) : decode( read.Bytes, stop );
            if ( decoded.Value is { } shapes &&
                 local is not null &&
                 local.Content.Instance == shapes.Instance &&
                 local.Content.Generation == shapes.Generation )
            {
                return new( local.Content, null, null );
            }

            return new( decoded.Value, null, decoded.Failure );
        }

        if ( !textOnly && local is { Published: false, Observed: { Finding: not ClipboardFinding.Unknown } observed } fallback &&
             observed ==
             await clipboard
                 .ObserveAsync( stop )
                 .ConfigureAwait( false ) )
        {
            return new( fallback.Content, null, null );
        }

        if ( read is null )
        {
            var missing = textOnly ? WorkerNoticeId.ClipboardTextMissing : WorkerNoticeId.ClipboardPasteUnavailable;

            return new( null, null, delivered.Failure ?? new FixedWorkerNotice( missing ) );
        }

        return new( null, read, null );
    }
}
