using System.Text;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class ContentTransfer
{
    /// <summary>How long reading and admitting an image from the clipboard may take, on the owner's clock.</summary>
    private static readonly TimeSpan ClipboardImageBudget = TimeSpan.FromSeconds( 10 );

    private void CopyAsMarkdown( CopyMarkdown request )
    {
        _workers.Start( request, async stop =>
        {
            var copied = await WriteText( SharpMarker.Domain.ProtocolNames.TextPlainUtf8, request.Text, stop )
                .ConfigureAwait( false );
            if ( !copied.Success )
            {
                return new OperationFailure( copied.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardCopyFailed ) );
            }

            return OperationCompletion<ShapeClipboardResult>.Noted( new MarkdownCopiedNotice( request.ItemCount ) );
        } );
    }

    private void CopyColor( ClipboardWrite request )
    {
        _workers.Start( request, async stop =>
        {
            var result = await WriteText( request.Mime, request.Text, stop )
                .ConfigureAwait( false );

            return result.Success ? new OperationMessage( "" ) : new OperationFailure( CopyFailure( result ) );
        } );
    }

    private void CopyText( TextClipboardWrite request )
    {
        _workers.Start( request, async stop =>
        {
            var result = await WriteText( request.Mime, request.Text, stop )
                .ConfigureAwait( false );

            return result.Success ? request.Completion : new OperationFailure( CopyFailure( result ) );
        } );
    }

    private static WorkerNotice CopyFailure( ProcessResult result ) => result.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardCopyFailed );

    private async Task<ProcessResult> WriteText( string mime, string text, CancellationToken stop )
    {
        var copied = await ShapesClipboard
            .ReplaceAsync( Encoding.UTF8.GetBytes( text ), mime, stop )
            .ConfigureAwait( false );

        if ( !copied.Success )
        {
            _logger.LogWarning( "Clipboard copy failed: exit {ExitCode}, failure {Failure}, stderr {Error}.", copied.ExitCode, copied.Failure, copied.Error );
        }

        return copied;
    }

    private void ReadColor( ColorClipboardRead request )
    {
        _workers.Start( request, async stop =>
        {
            var color = await _clipboard
                .ReadColorAsync( stop )
                .ConfigureAwait( false );

            return color.Success ? color.Text : new OperationFailure( color.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardReadFailed ) );
        } );
    }

    private void ReadImageClipboard( ClipboardRead request )
    {
        _workers.Start( request, async stop =>
        {
            using var budget = Deadline.Start( ClipboardImageBudget, _time, stop );
            var read = await _clipboard
                .ReadDetailedAsync( request.Mimes, budget.Token )
                .ConfigureAwait( false );

            var image = read.Value;
            if ( image is null )
            {
                return new OperationFailure( read.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ClipboardPngMissing ) );
            }

            return ImportedResult( _imageDecodeSlot.Run( budget.Token, ( ) => ImageImporter.Admit( image.Bytes, budget.Token ) ), "Clipboard image" );
        } );
    }
}
