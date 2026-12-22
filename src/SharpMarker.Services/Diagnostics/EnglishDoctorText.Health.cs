using System.Globalization;

namespace SharpMarker.Services.Diagnostics;

public sealed partial class EnglishDoctorText : DoctorText
{
    private readonly Func<string, string> _healthText;

    public override string CommandRefusal( ReceivedCommandRefusal refusal ) => refusal switch
    {
        ReceivedCommandRefusal.UnknownCommand => _healthText( "Unknown or unavailable command" ),
        ReceivedCommandRefusal.Stopping => _healthText( "Daemon is stopping" ),
        ReceivedCommandRefusal.QueueFull => _healthText( "Too many pending commands" ),
        ReceivedCommandRefusal.ShortcutExpired => _healthText( "Shortcut session expired" ),
        ReceivedCommandRefusal.Hidden => _healthText( "Overlay hid before it ran" ),
        ReceivedCommandRefusal.ValueRefused => _healthText( "The command did not accept its value" ),
        ReceivedCommandRefusal.CallerLeft => _healthText( "The caller stopped waiting before it ran" ),
        _ => _healthText( "Refused" )
    };

    public override string HealthSummary( int count )
    {
        if ( count == 0 )
        {
            return _healthText( "✓ Everything Wayscriber needs is here" );
        }

        return string.Format( CultureInfo.InvariantCulture, _healthText( "{0} need a look" ), count );
    }

    public override string CommandHistoryState( ReceivedCommandsState state ) => state switch
    {
        ReceivedCommandsState.Available => _healthText( "No commands received yet" ),
        ReceivedCommandsState.DaemonNotRunning => _healthText( "Daemon not running" ),
        ReceivedCommandsState.Unsupported => _healthText( "Unsupported by this daemon; restart after updating" ),
        ReceivedCommandsState.Timeout => _healthText( "Daemon did not answer within 1 s" ),
        _ => _healthText( "Could not read commands received" )
    };

    public override string CommandSource( ReceivedCommandSource source ) => source switch
    {
        ReceivedCommandSource.ActivationSocket => _healthText( "activation socket" ),
        ReceivedCommandSource.Tray => _healthText( "tray" ),
        _ => _healthText( "portal shortcut" )
    };

    public override string CommandResult( string? refusal )
    {
        if ( refusal is null )
        {
            return _healthText( "ran" );
        }

        return string.Format( CultureInfo.InvariantCulture, _healthText( "refused: {0}" ), refusal );
    }
}
