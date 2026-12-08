using System.Text.Json;
using SharpMarker.Services;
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

    private Task<RemoteCommandReply> RequestRemote( RemoteCommandRequest request, CancellationToken stop )
    {
        var received = new RemoteAsked( request, stop );
        if ( !_completions.Post( received ) )
        {
            received.Abandon( );
        }

        return received.Reply;
    }

    private void HandleRemote( RemoteAsked received )
    {
        if ( received.Stop.IsCancellationRequested || Showing.Stopped )
        {
            received.Abandon( );

            return;
        }

        if ( received.Request.Kind == RemoteRequestKind.ListCommands )
        {
            var catalogue = CommandListing.Describe( _controller.Commands, _controller.UiText, _controller.ExternalCommandRefusal );
            var data = JsonSerializer.SerializeToElement( catalogue, CliJson.Default.CommandList );
            received.Complete( new( RemoteReplyCode.Done, Data: data ) );

            return;
        }

        Showing.RequestRemoteCommand( received );
    }
}
