using Microsoft.Extensions.Logging;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>
/// What the user is told about a showing that comes differently than asked, or not at all. An overlay that opens on another monitor says so
/// itself. With no overlay, the desktop tells it - the daemon in one notification that later ones replace, a launch without the daemon in the
/// notification of a failed start. A failure is told once until a showing succeeds, so a repeated key press does not repeat it.
/// </summary>
internal sealed class ShowNotices( OwnerContext context, DesktopTools tools )
{
    /// <summary>The longest failure text a notification carries, in characters.</summary>
    private const int MaximumReasonLength = 200;

    private readonly ReplacingDesktopNotification _notification = new( tools.Notifier, tools.NotificationTimeoutSeconds,
        result => context.Completions.Post( new DesktopNotificationFinished( result.Feedback, DesktopNotifications.Problem( result ) ) ) );

    /// <summary>The failures told since a showing last succeeded.</summary>
    private readonly HashSet<string> _told = new( StringComparer.Ordinal );

    private ApplicationText Text => context.Host.LanguageText;

    /// <summary>The notifications still being sent; shutdown waits for them, so one about a failed launch arrives.</summary>
    internal Task Sends { get; private set; } = Task.CompletedTask;

    /// <summary>The overlay opens, but not on <paramref name="missing"/>, the monitor it was asked for: said when that is the preferred one.</summary>
    internal void Opening( string? missing )
    {
        if ( missing is not null && missing == context.Host.Config.Overlay.PreferredOutput )
        {
            context.Controller.Tell( context.Controller.UiText.AppNotices.PreferredOutputMissing( missing ) );
        }
    }

    /// <summary>The overlay is up and takes input, so a failure after this is news again.</summary>
    internal void Succeeded( ) => _told.Clear( );

    /// <summary>Something else holds the overlay, so a show or hide was refused.</summary>
    internal void Refused( string reason ) => Replace( Text.Tray.TrayShowOverlay, reason );

    /// <summary>The compositor the daemon was started in is gone, so it stops instead of failing at each showing.</summary>
    internal void DisplayEnded( )
    {
        context.Logger.LogInformation( "The compositor this daemon was started in has ended; saving and stopping." );
        Replace( Text.Tray.OverlayNotOpened, Text.Tray.DesktopSessionEnded );
    }

    /// <summary>The overlay could not be made, or its connection failed before it took input. A cancelled showing is not a failure.</summary>
    internal void Failed( Exception error )
    {
        if ( error is not OperationCanceledException )
        {
            Failed( Reason( error ) );
        }
    }

    /// <summary>The overlay closed by itself before it took input.</summary>
    internal void Closed( OverlayExitReason reason ) => Failed( Text.Tray.OverlayClosed( reason ) );

    private void Failed( string reason )
    {
        if ( !_told.Add( reason ) )
        {
            return;
        }

        var body = CliOutput.WithNextStep( reason, Text.Cli.Captions[CliCaption.SeeDoctor] );
        if ( context.Launch.Daemon )
        {
            Replace( Text.Tray.OverlayNotOpened, body );
        }
        else
        {
            Sends = StartupFailure.TellAsync( Text.Services.StartupFailureTitle, body, tools.Notifier, tools.NotificationTimeoutSeconds );
        }
    }

    private void Replace( string title, string body ) => Sends = _notification.ShowAsync( title, body, CancellationToken.None );

    /// <summary>The first line of the failure's own text where that text is written for people; the kind of failure otherwise.</summary>
    private static string Reason( Exception error )
    {
        if ( error is not (IOException or InvalidOperationException) )
        {
            return error.GetType( ).Name;
        }

        var line = error.Message.AsSpan( ).Trim( );
        var end = line.IndexOfAny( '\r', '\n' );
        if ( end >= 0 )
        {
            line = line[..end];
        }

        return line.Length > MaximumReasonLength ? string.Concat( line[..MaximumReasonLength], "…" ) : line.ToString( );
    }
}
