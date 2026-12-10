using System.Text.Json;
using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;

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
        lock ( Showing.StopGate )
        {
            if ( Showing.Stopped || !_completions.Post( received ) )
            {
                received.Abandon( );
            }
        }

        return request.Kind == RemoteRequestKind.Status ? WithCapabilitiesAsync( received.Reply, stop ) : received.Reply;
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
            ReplyWithListing( received );

            return;
        }

        if ( received.Request.Kind == RemoteRequestKind.Status )
        {
            var snapshot = JsonSerializer.SerializeToElement( SnapshotStatus( ), CliJson.Default.StatusReport );
            received.Complete( new( RemoteReplyCode.Done, Data: snapshot ) );

            return;
        }

        Showing.RequestRemoteCommand( received );
    }

    private void ReplyWithListing( RemoteAsked received )
    {
        var text = received.ReplyText( _controller.UiText );
        var commands = ReferenceEquals( text, _controller.UiText ) ? _controller.Commands : new CommandCatalog( Config, text.Commands, text.Drag );
        var catalogue = CommandListing.Describe( commands, text, Config, name => _controller.ExternalCommandRefusal( name, text ) );
        var data = JsonSerializer.SerializeToElement( catalogue, CliJson.Default.CommandList );

        received.Complete( new( RemoteReplyCode.Done, Data: data ) );
    }

    private StatusReport SnapshotStatus( )
    {
        var state = _controller.State;
        var tools = state.Session.Tools;
        var tool = tools.CurrentTool;
        var style = tools.StyleFor( tool );
        var board = state.Session.Document.ActiveBoard;
        var page = state.Scene;

        return new( CliOutput.Token( _daemonMode ? StatusHost.Daemon : StatusHost.Standalone ), Overlay is { HasActivated: true },
            CliOutput.Token( StatusMode( ) ), CliOutput.Token( state.Recording ), CliOutput.Token( tool ), style.Stroke.ToHex( ), style.Width,
            new( board.Id.Value, board.Name ), new( page.Id.Value.ToString( ), page.Name ), _persistence.ActivePath,
            Environment.ProcessId, Environment.WorkingSet, AppBuild.InformationalVersion ?? "", _configStore.WritePath, LogFile,
            DaemonInstance.ActivationPath( _paths.StateDirectory ), Config.Capture.Enabled );
    }

    private StatusOverlayMode StatusMode( )
    {
        var view = _controller.State.Viewport;
        if ( _controller.Passthrough )
        {
            return StatusOverlayMode.Passthrough;
        }

        if ( view.Zoom > 1 )
        {
            return StatusOverlayMode.Zoom;
        }

        return view.Frozen is not null ? StatusOverlayMode.Frozen : StatusOverlayMode.Draw;
    }

    private async Task<RemoteCommandReply> WithCapabilitiesAsync( Task<RemoteCommandReply> response, CancellationToken stop )
    {
        var reply = await response
            .WaitAsync( stop )
            .ConfigureAwait( false );
        if ( reply is not { Code: RemoteReplyCode.Done, Data: { } data } )
        {
            return reply;
        }

        var status = JsonSerializer.Deserialize( data, CliJson.Default.StatusReport );
        if ( status is null )
        {
            return new( RemoteReplyCode.Unavailable );
        }

        var capabilities = await AppDoctor.CaptureCapabilitiesAsync( status.CaptureEnabled, _time, stop )
            .ConfigureAwait( false );
        var snapshot = JsonSerializer.SerializeToElement( status with { Capabilities = capabilities }, CliJson.Default.StatusReport );

        return reply with { Data = snapshot };
    }
}
