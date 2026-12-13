using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>
/// Publishes a rendered SVG batch. When a later delivery fails or is canceled, the files already published stay where they are, never
/// deleted, and the failure names them with what stopped the batch.
/// </summary>
internal static class SvgBatchDelivery
{
    private const string PageNumberSeparator = "-";

    internal static async Task<OperationCompletion<OperationMessage>> DeliverAsync( CaptureDeliveryService delivery, bool exitAfterCapture,
        SaveSvg request, IReadOnlyList<SvgFile> files, CaptureConfig config, CancellationToken stop )
    {
        var saved = new List<string>( files.Count );
        WorkerNotice? feedback = null;
        try
        {
            for ( var index = 0; index < files.Count; index++ )
            {
                var name = new CaptureName( SvgName( request, index ), request.Board, files[index].Page );
                var result = await delivery
                    .DeliverAsync( files[index].Svg, "file", config, name, stop, drawings: false, app: null, window: null, collectTemporaries: index == 0 )
                    .ConfigureAwait( false );

                if ( !result.Success || result.SavedPath is null )
                {
                    return new OperationFailure( Stopped( saved, result.Feedback ) );
                }

                saved.Add( result.SavedPath );
                feedback = result.Feedback;
            }
        }
        catch ( OperationCanceledException ) when ( saved.Count > 0 )
        {
            return new OperationFailure( Stopped( saved, WorkerNoticeId.OperationCanceled ) );
        }

        if ( files.Count > 1 )
        {
            feedback = new SvgFilesSavedNotice( files.Count );
        }

        return new OperationMessage( feedback ?? new FixedWorkerNotice( WorkerNoticeId.SvgExportFailed ), exitAfterCapture, saved[^1] );
    }

    private static string SvgName( SaveSvg request, int index ) =>
        request.NumberFiles ? request.Name + PageNumberSeparator + (index + 1).ToString( CultureInfo.InvariantCulture ) : request.Name;

    /// <summary>What stopped the batch, naming the files it already published when there are any.</summary>
    private static WorkerNotice Stopped( List<string> saved, WorkerNotice reason ) => saved.Count == 0 ? reason : new SvgPagesKeptNotice( [.. saved], reason );
}
