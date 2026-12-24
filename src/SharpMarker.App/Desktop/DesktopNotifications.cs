using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>
/// Worker sends and owner-thread notification feedback. A send that fails is logged once for each kind of failure, and its message waits for
/// the next showing, which tells it.
/// </summary>
internal sealed class DesktopNotifications( OwnerContext owner, DesktopTools tools )
{
    /// <summary>The kinds of failure the log already has.</summary>
    private readonly HashSet<string> _logged = new( StringComparer.Ordinal );

    private WorkerNotice? _failure;

    private string? _unseen;

    internal void Send( string title, string message ) => owner.Jobs.Track( OwnerJob.Notification, SendAsync( title, message ) );

    internal async Task SendAsync( string title, string message )
    {
        var unseen = owner.Controller.UiText.AppNotices.NoticeAndWarning( title, message );
        var result = await DesktopNotification.ShowAsync( title, message, CancellationToken.None,
                tools.Notifier, timeoutSeconds: tools.NotificationTimeoutSeconds )
            .ConfigureAwait( false );

        owner.Post( new DesktopNotificationFinished( result.Feedback, Problem( result ), result.Success ? null : unseen ) );
    }

    /// <summary>What ended a send that did not deliver its notification, in English for the log; null when it did, or was cancelled.</summary>
    internal static string? Problem( ProcessResult result )
    {
        if ( result.Success || result.Failure is ProcessFailure.Canceled )
        {
            return null;
        }

        return result.Failure is { } failure ? failure.ToString( ) : $"exit code {result.ExitCode}";
    }

    internal void Completed( DesktopNotificationFinished finished )
    {
        if ( finished.Problem is { } problem && _logged.Add( problem ) )
        {
            owner.Logger.LogWarning( "A desktop notification could not be shown: {Problem}.", problem );
        }

        _failure = finished.Failure ?? _failure;
        _unseen = finished.Unseen ?? _unseen;
    }

    internal void AfterStep( )
    {
        if ( owner.Host.Overlay is not { } overlay )
        {
            return;
        }

        if ( _failure is { } failure )
        {
            _failure = null;
            owner.Controller.ReportWorkerNotice( failure );
            overlay.RequestFrame( );
        }

        // The opening tells notices of its own, so the message waits until the overlay is up.
        if ( overlay.HasActivated && _unseen is { } unseen )
        {
            _unseen = null;
            TellUnseen( unseen );
            overlay.RequestFrame( );
        }
    }

    private void TellUnseen( string unseen )
    {
        var controller = owner.Controller;
        if ( controller.State.Notices.Text is { } notice && !unseen.Contains( notice, StringComparison.Ordinal ) )
        {
            unseen = controller.UiText.AppNotices.NoticeAndWarning( notice, unseen );
        }

        controller.Tell( unseen );
    }
}
