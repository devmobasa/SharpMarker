using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private void LogOverlayOperation( OperationId operation, OperationSlot slot, OperationLifetimeChange change ) =>
        _logger.LogInformation( "Overlay operation {Operation} ({Kind}) {Change}.", operation.Value, OperationSpecs.For( slot ).Name, change );

    /// <summary>
    /// A worker's completion: a session file operation it ran no longer runs, the image decodes take theirs, and the controller gets every
    /// other completion, except a session file delivery, which the session coordinator retypes first.
    /// </summary>
    private void HandleService( ServiceCompleted service )
    {
        Sessions.FileOperationEnded( service.Operation );
        var completion = service.Take( );
        Content.Decodes.ObjectCompleted( service.Operation, completion );
        if ( completion is not OperationCompletion<SessionFileDelivery> delivered )
        {
            Content.Decodes.BackgroundCompleted( service.Operation, completion );
            ApplyCompletion( service.Operation, completion );

            return;
        }

        Sessions.Deliver( service.Operation, delivered );
    }

    public void ApplyCompletion( OperationId operation, OperationCompletion completion )
    {
        Desktop.NotifyHiddenActivity( operation, completion );
        var outcome = _controller.Handle( new Completed( _time.GetTimestamp( ), operation, completion ) );
        foreach ( var effect in outcome.Effects )
        {
            Effects( effect );
        }
    }
}
