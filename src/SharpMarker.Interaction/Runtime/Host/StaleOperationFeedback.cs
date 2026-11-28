using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Feedback that still belongs to the owner when cancellation rejects an operation's payload.</summary>
internal static class StaleOperationFeedback
{
    internal static void Deliver( AppState state, UiText text, OperationId operation, OperationSlot slot, OperationCompletion completion )
    {
        if ( slot == OperationSlot.Export && completion.Failure?.Feedback is MarkdownExportNotice { Key: MarkdownExportTextKey.CleanupFailed } )
        {
            // Cancellation rejects the export result, but its cleanup warning still needs the owner's attention.
            state.Notices.Tell( completion.Describe( text ) );
        }

        var review = state
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( );

        if ( slot == OperationSlot.ReviewDelivery )
        {
            review?.Delivered( operation, completion.As<OperationMessage>( ) );
        }

        if ( slot == OperationSlot.ShapeClipboard )
        {
            var description = completion.Describe( text );
            var message = description.Length > 0 ? description : text.RuntimeNotices.ImageInsertionCanceledOrTimedOut;
            review?.Imported( operation, false, message );
        }
    }
}
