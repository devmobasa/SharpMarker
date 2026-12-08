using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    private const int MaximumPendingCommands = 16;

    public void RequestCommand( string name, bool fromActivationSocket = false )
    {
        if ( Stopped )
        {
            _receipts.RefuseReceipt( ReceivedCommandRefusal.Stopping );

            return;
        }

        if ( !DaemonCommands.IsCommand( name ) )
        {
            _receipts.RefuseReceipt( ReceivedCommandRefusal.UnknownCommand );
            _logger.LogWarning( "Daemon command {Command} was refused: unknown or unavailable command name.", name );

            return;
        }

        if ( name == CommandNames.Exit )
        {
            ExitFromDaemonCommand( );

            return;
        }

        if ( Current is ShowingState.Open )
        {
            RunDaemonCommand( name );

            return;
        }

        QueueCommand( name, fromActivationSocket: fromActivationSocket );
    }

    private void QueueCommand( string name, RemoteAsked? remote = null, bool fromActivationSocket = false )
    {
        if ( Overlay is null && Current is not ShowingState.FindingOutput )
        {
            Show( );
            if ( Current is not ShowingState.ShowQueued )
            {
                _receipts.RefuseReceipt( OperationBusyReason( ) );
                remote?.Complete( new( RemoteReplyCode.Refused, OperationBusyReason( ) ) );

                return;
            }
        }
        else if ( Current is ShowingState.HideQueued )
        {
            Transition( new ShowingEvent.ReopenAsked( ) );
        }

        if ( _pending.Commands.Length >= MaximumPendingCommands )
        {
            _receipts.RefuseReceipt( ReceivedCommandRefusal.QueueFull );
            remote?.Complete( new( RemoteReplyCode.Refused, _receipts.RefusalText( ReceivedCommandRefusal.QueueFull ) ) );
            if ( !_pending.QueueReported )
            {
                _pending = _pending with { QueueReported = true };
                _logger.LogWarning( "Pending daemon command limit ({Limit}) reached; further commands for this showing are refused.", MaximumPendingCommands );
            }

            return;
        }

        var command = new QueuedCommand( name, _receipts.Receiving, remote, fromActivationSocket );
        _pending = _pending with { Commands = _pending.Commands.Add( command ) };
    }

    private void ExitFromDaemonCommand( )
    {
        // An idle hidden overlay needs no suspension, save or update check.
        if ( IsOverlayIdleAndHidden( ) )
        {
            return;
        }

        var outcome = _controller.ExecuteShortcut( CommandNames.Exit );
        if ( outcome.Effects.Any( effect => effect is Exit ) )
        {
            Transition( new ShowingEvent.ReopenDropped( ) );
        }

        _host.Run( outcome );
    }

    private bool IsOverlayIdleAndHidden( ) => Current is ShowingState.Hidden && _pending.Commands.IsEmpty;

    private void RunDaemonCommand( string name )
    {
        var resolved = DaemonCommands.ResolveInDaemon( name, _host.Config );
        if ( !_controller.Commands.All.Any( command => command.Name == resolved ) )
        {
            _logger.LogWarning( "Daemon command {Command} was refused: no command resolves from {Name}.", resolved, name );

            return;
        }

        _receipts.ObserveCommandRefusal( resolved );
        _host.Run( _controller.ExecuteShortcut( resolved ) );
    }

    private void ClearCommands( ) => _pending = _pending with { Commands = [], QueueReported = false };

    /// <summary>
    /// Drops the commands queued for the showing to come, refusing each one's receipt with <paramref name="reason"/>, so the command history
    /// never records a dropped command as run.
    /// </summary>
    private void DropCommands( string reason )
    {
        RefuseCommands( _pending.Commands, reason );
        ClearCommands( );
    }

    private void RefuseCommands( ImmutableArray<QueuedCommand> commands, string reason )
    {
        foreach ( var command in commands )
        {
            _receipts.RefuseReceipt( command.Receipt, reason );
            command.Remote?.Complete( new( RemoteReplyCode.Refused, reason ) );
        }
    }

    /// <summary>Why a hide drops the commands queued for the showing it ends.</summary>
    private string HiddenRefusal => _receipts.RefusalText( ReceivedCommandRefusal.Hidden );

    /// <summary>Why an opening that ended in a stop or a hide drops the commands it had yet to run.</summary>
    private string OpeningEndedRefusal => Stopped ? _receipts.RefusalText( ReceivedCommandRefusal.Stopping ) : HiddenRefusal;

    private void RunQueuedCommand( QueuedCommand command )
    {
        if ( command.Remote is { } remote )
        {
            RunRemoteCommand( command.Name, remote );
        }
        else if ( command.FromActivationSocket && !_host.Config.Daemon.AllowRemoteControl )
        {
            _receipts.RefuseReceipt( _controller.UiText.Feedback.Results[ResultTextKey.RemoteControlDisabled] );
        }
        else
        {
            RunDaemonCommand( command.Name );
        }
    }

    private void OpenCommands( )
    {
        // BeforeShown can run again after a resize. Retire each command before running its effects, so it runs only once.
        var commands = _pending.Commands;
        ClearCommands( );
        for ( var index = 0; index < commands.Length; index++ )
        {
            // An opening that ended in a stop or a hide runs no more of them; each one left is refused, so none is recorded as run.
            if ( Stopped || Current is ShowingState.HideQueued )
            {
                RefuseCommands( commands[index..], OpeningEndedRefusal );

                return;
            }

            _receipts.Receiving = commands[index].Receipt;
            try
            {
                RunQueuedCommand( commands[index] );
            }
            finally
            {
                _receipts.Receiving = 0;
            }
        }
    }
}
