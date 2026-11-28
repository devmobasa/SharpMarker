using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>Worker sends and owner-thread notification feedback, retained while the overlay is hidden.</summary>
internal sealed class DesktopNotifications( OwnerContext owner, DesktopTools tools )
{
    private WorkerNotice? _failure;

    internal async Task SendAsync( string title, string message )
    {
        var result = await DesktopNotification.ShowAsync( title, message, CancellationToken.None,
                tools.Notifier, timeoutSeconds: tools.NotificationTimeoutSeconds )
            .ConfigureAwait( false );
        owner.Completions.Post( new DesktopNotificationFinished( result.Feedback ) );
    }

    internal void Completed( WorkerNotice? failure )
    {
        if ( failure is not null )
        {
            _failure = failure;
        }
    }

    internal void AfterStep( )
    {
        if ( owner.Host.Overlay is { } overlay && _failure is { } failure )
        {
            _failure = null;
            owner.Controller.ReportWorkerNotice( failure );
            overlay.RequestFrame( );
        }
    }
}
