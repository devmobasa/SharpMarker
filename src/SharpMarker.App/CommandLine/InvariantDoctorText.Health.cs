using System.Globalization;

using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

internal sealed partial class InvariantDoctorText
{
    public override string CommandRefusal( ReceivedCommandRefusal refusal ) => refusal switch
    {
        ReceivedCommandRefusal.UnknownCommand => "Unknown or unavailable command",
        ReceivedCommandRefusal.Stopping => "Daemon is stopping",
        ReceivedCommandRefusal.QueueFull => "Too many pending commands",
        ReceivedCommandRefusal.ShortcutExpired => "Shortcut session expired",
        ReceivedCommandRefusal.Hidden => "Overlay hid before it ran",
        ReceivedCommandRefusal.ValueRefused => "The command did not accept its value",
        ReceivedCommandRefusal.CallerLeft => "The caller stopped waiting before it ran",
        _ => "Refused"
    };

    public override string HealthSummary( int count )
    {
        if ( count == 0 )
        {
            return "✓ Everything Wayscriber needs is here";
        }

        return string.Format( CultureInfo.InvariantCulture, "{0} need a look", count );
    }

    public override string CommandHistoryState( ReceivedCommandsState state ) => state switch
    {
        ReceivedCommandsState.Available => "No commands received yet",
        ReceivedCommandsState.DaemonNotRunning => "Daemon not running",
        ReceivedCommandsState.Unsupported => "Unsupported by this daemon; restart after updating",
        ReceivedCommandsState.Timeout => "Daemon did not answer within 1 s",
        _ => "Could not read commands received"
    };

    public override string CommandSource( ReceivedCommandSource source ) => source switch
    {
        ReceivedCommandSource.ActivationSocket => "activation socket",
        ReceivedCommandSource.Tray => "tray",
        _ => "portal shortcut"
    };

    public override string CommandResult( string? refusal )
    {
        if ( refusal is null )
        {
            return "ran";
        }

        return string.Format( CultureInfo.InvariantCulture, "refused: {0}", refusal );
    }
}
