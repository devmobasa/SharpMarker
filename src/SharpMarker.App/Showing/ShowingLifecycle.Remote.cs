using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    private readonly List<RemoteCommandWait> _remoteWaits = [];

    internal void RequestRemoteCommand( RemoteAsked received )
    {
        var request = received.Request;
        if ( request.Kind == RemoteRequestKind.Question )
        {
            Questions.Request( request, received.Stop, received.Complete, _host.Config.Daemon.AllowRemoteControl, Current.WantsShowing,
                received.RequestedText?.Runtime );

            return;
        }

        var alias = DaemonCommands.Resolve( request.Command! );
        var name = DaemonCommands.ResolveInDaemon( alias?.CommandName ?? request.Command!, _host.Config );
        var command = RemoteCommand( name );
        if ( command is null && alias is not { WayscriberAlias: true, CommandName: null } )
        {
            received.Complete( new( RemoteReplyCode.UnknownCommand ) );

            return;
        }

        if ( !_host.Config.Daemon.AllowRemoteControl )
        {
            var text = received.ReplyText( _controller.UiText );
            received.Complete( new( RemoteReplyCode.Refused, text.Feedback.Results[ResultTextKey.RemoteControlDisabled] ) );

            return;
        }

        if ( command is null && alias is not null )
        {
            RunRemoteControlAlias( received, alias.Control );

            return;
        }

        var canonical = command!.Name;
        if ( Current is ShowingState.Open || canonical == CommandNames.Exit )
        {
            RunRemoteCommand( canonical, received );

            return;
        }

        QueueCommand( canonical, received );
    }

    private CommandDef? RemoteCommand( string name ) => _controller.Commands.All.FirstOrDefault(
        command => CommandArguments.CanCall( command.Specification ) && (command.Name == name || command.Id.Value == name) );

    private void RunRemoteCommand( string name, RemoteAsked received )
    {
        if ( received.Stop.IsCancellationRequested )
        {
            received.Abandon( );

            return;
        }

        if ( name == CommandNames.Exit && received.Request.Value is null && IsOverlayIdleAndHidden( ) )
        {
            received.Complete( new( RemoteReplyCode.Done ) );

            return;
        }

        var text = received.ReplyText( _controller.UiText );
        var result = _controller.ExecuteExternalCommand( _controller.Commands.Get( name ), received.Request.Value, received.Request.Origin, text );
        if ( result.Reason is { } refusal )
        {
            var code = result.Error switch
            {
                ExternalCommandError.InvalidValue => RemoteReplyCode.InvalidRequest,
                ExternalCommandError.TargetMissing => RemoteReplyCode.TargetMissing,
                ExternalCommandError.MatchedSeveral => RemoteReplyCode.MatchedSeveral,
                _ => RemoteReplyCode.Refused
            };

            received.Complete( new( code, refusal, result.Candidates ) );

            return;
        }

        if ( name == CommandNames.Exit && result.Outcome.Effects.Any( effect => effect is Exit ) )
        {
            Transition( new ShowingEvent.ReopenDropped( ) );
            _host.Run( result.Outcome );
            received.Complete( new( RemoteReplyCode.Done ) { AfterEndpointClosed = !_daemonMode } );

            return;
        }

        var save = received.Request.Wait ? result.Outcome.Effects.OfType<SaveSession>( ).FirstOrDefault( ) : null;
        if ( save is not null )
        {
            RunRemoteSave( received, result.Outcome, save );

            return;
        }

        var picking = received.Request.Wait && _controller.TryTrackRegionScreenshot( name,
            ( operation, reason ) => FinishRegionPick( received, operation, reason ) );
        _host.Run( result.Outcome );
        if ( !picking )
        {
            FinishOrWait( received, result.Outcome );
        }
    }

    private void FinishRegionPick( RemoteAsked received, OperationId? operation, Func<UiText, string>? reason )
    {
        if ( received.Stop.IsCancellationRequested || Stopped )
        {
            received.Abandon( );

            return;
        }

        if ( operation is { } id )
        {
            WaitForOperations( received, [id] );

            return;
        }

        var text = received.ReplyText( _controller.UiText );
        received.Complete( new( RemoteReplyCode.Refused, reason?.Invoke( text ) ?? text.Workers.Messages[WorkerNoticeId.OperationCanceled] ) );
    }

    private void RunRemoteControlAlias( RemoteAsked received, DaemonControl control )
    {
        if ( received.Request.Value is not null )
        {
            received.Complete( new( RemoteReplyCode.InvalidRequest ) );

            return;
        }

        var result = control switch
        {
            DaemonControl.DrawOn => new DrawRequested( DrawAction.Press, received.Request.ClientTime ),
            DaemonControl.DrawOff => new DrawRequested( DrawAction.Release, received.Request.ClientTime ),
            DaemonControl.DrawToggle => new DrawRequested( DrawAction.Toggle ),
            _ => ( OwnerResult ) new PassthroughRequested( )
        };

        Control( result );
        var text = _controller.UiText;
        var label = CommandListing.ControlLabel( text, _controller.Commands, control );
        _controller.Tell( text.Feedback.OutsideCommand( label, received.Request.Origin == ExternalCommandOrigin.Agent ) );
        received.Complete( new( RemoteReplyCode.Done ) );
    }

    private void FinishOrWait( RemoteAsked received, Outcome outcome )
    {
        if ( received.Request.Wait )
        {
            var operations = outcome.Effects
                .OfType<OperationRequest>( )
                .Select( request => request.Operation )
                .Distinct( )
                .ToArray( );

            if ( operations.Length > 0 )
            {
                WaitForOperations( received, operations );

                return;
            }
        }

        received.Complete( new( RemoteReplyCode.Done ) );
    }

    private void WaitForOperations( RemoteAsked received, OperationId[] operations )
    {
        var history = _controller.State.Operations.History;
        _remoteWaits.Add( new( received, operations, history.Entry ) );
    }

    private void FinishRemoteWaits( )
    {
        for ( var index = _remoteWaits.Count - 1; index >= 0; index-- )
        {
            var wait = _remoteWaits[index];
            var text = wait.Received.ReplyText( _controller.UiText );
            var reply = wait.Result( text );
            if ( wait.Received.Stop.IsCancellationRequested || (Stopped && reply is null) )
            {
                reply = new( RemoteReplyCode.Unavailable );
            }
            else if ( Stopped && reply is not null )
            {
                reply = reply with { AfterEndpointClosed = true };
            }

            if ( reply is not null )
            {
                _remoteWaits.RemoveAt( index );
                wait.Received.Complete( reply );
            }
        }
    }

    private void RunRemoteSave( RemoteAsked received, Outcome outcome, SaveSession save )
    {
        foreach ( var effect in outcome.Effects )
        {
            if ( ReferenceEquals( effect, save ) )
            {
                _ = ReportRemoteSave( received, save );
            }
            else
            {
                _host.Effects( effect );
            }
        }

        Overlay?.RequestFrame( );
    }

    private async Task ReportRemoteSave( RemoteAsked received, SaveSession save )
    {
        try
        {
            var text = received.ReplyText( _controller.UiText );
            var reply = await _hooks.SaveAndReport( save.Snapshot, text, received.Stop ).ConfigureAwait( false );
            received.Complete( reply );
        }
        catch ( OperationCanceledException ) when ( received.Stop.IsCancellationRequested )
        {
            received.Abandon( );
        }
    }
}
