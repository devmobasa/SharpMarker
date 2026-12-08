using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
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
    internal void RequestRemoteCommand( RemoteAsked received )
    {
        var request = received.Request;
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
            received.Complete( new( RemoteReplyCode.Refused, _controller.UiText.Feedback.Results[ResultTextKey.RemoteControlDisabled] ) );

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

        var result = _controller.ExecuteExternalCommand( _controller.Commands.Get( name ), received.Request.Value, received.Request.Origin );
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
        }

        _host.Run( result.Outcome );
        received.Complete( new( RemoteReplyCode.Done ) );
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
        received.Complete( new( RemoteReplyCode.Done ) );
    }
}
