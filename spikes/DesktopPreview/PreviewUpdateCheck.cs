using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Updates;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The host's side of the shared release check. It asks the release feed for a newer version and offers its page; it downloads nothing.
/// A check the user asks for always answers. An automatic one runs only with <c>daemon.updateCheck</c> on and the ink hidden, at most once per
/// <c>daemon.updateCheckHours</c>, announces each release once and fails quietly.
/// </summary>
internal sealed class PreviewUpdateCheck( PreviewSession session, HttpClient http, string recordPath, TimeProvider time ) : IDisposable
{
    private readonly string _version = BuildInfo.Parse( PreviewBuild.Version ).Version;

    private readonly CancellationTokenSource _lifetime = new( );

    private UpdateCheckRecord? _record;

    private ITimer? _timer;

    private bool _checking;

    /// <summary>The newer release the last feed answer found, which the tray offers until a later answer says otherwise.</summary>
    internal ReleaseAvailableNotice? Available { get; private set; }

    /// <summary>The last check that was started.</summary>
    internal Task Work { get; private set; } = Task.CompletedTask;

    internal bool ChecksAutomatically => Settings.UpdateCheck && !ReleaseUpdateCheck.IsDisabled && !session.Preferences.UpdateSettingsInvalid;

    private DaemonConfig Settings => session.Preferences.Authored.Daemon;

    private UpdateCheckRecord Record => _record ??= UpdateCheckRecord.Load( recordPath );

    /// <summary>Gives the running app's session its release check over the network. Tests make their own with a fake feed.</summary>
    internal static void Attach( PreviewSession session, AppPaths paths, TimeProvider time )
    {
        var updates = new PreviewUpdateCheck( session, ReleaseFeedClient.CreateHttpClient( ), paths.UpdateCheckRecord, time );
        session.Links.Updates = updates;
        updates.Start( );
    }

    /// <summary>Looks from time to time whether an automatic check is due.</summary>
    internal void Start( ) => Arm( TimeSpan.FromMinutes( FirstLookMinutes ) );

    internal void Check( bool manual )
    {
        session.CheckOwner( );
        var refusal = Refusal( );
        if ( refusal is null && (manual || IsAutomaticCheckDue( )) )
        {
            Work = RunAsync( manual );
        }
        else if ( refusal is not null && manual )
        {
            session.TellHostNotice( refusal );
        }
    }

    public void Dispose( )
    {
        _timer?.Dispose( );
        _lifetime.Cancel( );
        http.Dispose( );
    }

    private void Arm( TimeSpan delay )
    {
        _timer?.Dispose( );
        _timer = time.CreateTimer( _ => Dispatcher.UIThread.Post( LookAgain ), null, delay, Timeout.InfiniteTimeSpan );
    }

    private void LookAgain( )
    {
        if ( _lifetime.IsCancellationRequested )
        {
            return;
        }

        Check( manual: false );
        Arm( TimeSpan.FromMinutes( LookMinutes ) );
    }

    /// <summary>Why no check can start now; null when one can.</summary>
    private string? Refusal( )
    {
        var text = session.Controller.UiText.AppNotices;
        if ( ReleaseUpdateCheck.IsDisabled )
        {
            return text.UpdateDisabled( ReleaseUpdateCheck.DisableEnvironmentVariable );
        }

        if ( session.Preferences.UpdateSettingsInvalid )
        {
            return text.UpdateSettingsInvalid;
        }

        return _checking ? text.UpdateAlreadyChecking : null;
    }

    private bool IsAutomaticCheckDue( )
    {
        var showing = session.Profile.OverlayShowing?.Invoke( ) ?? false;

        return Settings.UpdateCheck && !showing && Record.Due( time.GetUtcNow( ), Settings.UpdateCheckHours );
    }

    private async Task RunAsync( bool manual )
    {
        var controller = session.Controller;
        var operations = controller.State.Operations;
        var activity = operations
            .Admit( OperationSlot.UpdateCheck, controller.UiText.Operations, retryCommand: CommandNames.CheckUpdates )
            .Id;

        _checking = true;
        if ( manual )
        {
            session.TellHostNotice( controller.UiText.AppNotices.UpdateChecking );
        }

        var result = await AskFeedAsync( Settings );
        _checking = false;
        if ( _lifetime.IsCancellationRequested )
        {
            return;
        }

        var message = result.Feedback.Format( session.Controller.UiText );
        operations.Complete( activity, out _, result.Failed ? message : null );
        await ShowAsync( result, message, manual );
    }

    /// <summary>Asks the feed away from the owner. A check that fails in a way nobody listed still answers, so it never stays "already checking".</summary>
    private async Task<UpdateResult> AskFeedAsync( DaemonConfig settings )
    {
        var stop = _lifetime.Token;
        try
        {
            return await Task.Run( ( ) => new ReleaseUpdateCheck( http, _version, settings ).RunAsync( stop ), stop );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( !stop.IsCancellationRequested )
            {
                session.Links.Failures.Report( PreviewFailureNames.UpdateCheck, error );
            }

            return new( new UpdateFailedNotice( new FixedWorkerNotice( WorkerNoticeId.OperationFailed ) ), Failed: true );
        }
    }

    private async Task ShowAsync( UpdateResult result, string message, bool manual )
    {
        var now = time.GetUtcNow( );
        if ( !result.Failed )
        {
            Available = result.Feedback as ReleaseAvailableNotice;
            session.Controller.ConfigurePaletteUpdate( new( now, result.Available ) );
        }

        var announces = !manual && Settings.UpdateNotify && result.Available is { } release && !Record.WasAnnounced( release );
        var record = Record;
        var encoded = record.Remember( now, announces ? result.Available : null );
        if ( manual || announces )
        {
            session.TellHostNotice( message );
        }
        else
        {
            session.NotifyOperationChanged( );
        }

        await Task.Run( ( ) => record.Write( encoded ) );
    }

    private const int FirstLookMinutes = 1;

    private const int LookMinutes = 10;
}
