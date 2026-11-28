using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>What a board's Markdown export tells the user once its worker has saved it, or not.</summary>
internal static class MarkdownExportCompletion
{
    /// <summary>
    /// A saved folder is offered with its document's path, and with the warning when only the folder's flush failed, as a screenshot whose
    /// flush failed is; an export that saved nothing is a failure.
    /// </summary>
    internal static OperationCompletion<OperationMessage> From( CaptureFileResult result )
    {
        return result switch
        {
            CaptureFileResult.Published confirmed => Confirmed( confirmed.Path ),
            CaptureFileResult.PublishedUnconfirmed warning => new OperationMessage( warning.Warning, savedPath: warning.Path ),
            CaptureFileResult.NotPublished failed => new OperationFailure( failed.Failure ),
            null => throw new InvalidOperationException( )
        };
    }

    private static OperationMessage Confirmed( string path )
    {
        var folder = Path.GetDirectoryName( path )!;
        var feedback = new MarkdownExportNotice( MarkdownExportTextKey.Saved, folder );

        return new( feedback, savedPath: path );
    }
}
