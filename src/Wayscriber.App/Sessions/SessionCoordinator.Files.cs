using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Notices;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Services.Images;
using Wayscriber.Services.Persistence;

namespace Wayscriber.App;

internal sealed record SessionFileDelivery( SessionOperationResult Result, ImmutableArray<RecentSessionItem> Recent, SessionFileAction Action ) : IDisposable
{
    internal RecentSessionRestore? Forgotten { get; init; }

    internal bool RecentRestored { get; init; }

    internal SessionReservations? Reservations { get; init; }

    internal ImmutableArray<RedactionMode> VisualOnlyModes { get; init; } = [];

    /// <summary>What Info read from the saved file.</summary>
    internal SessionFileSummary? Summary { get; init; }

    /// <summary>Why Info could not read the saved root, when it exists; the owner words it in the selected language.</summary>
    internal LoadError? SummaryError { get; init; }

    /// <summary>Where Clear kept the previous drawing.</summary>
    internal string? RecoveryPath { get; init; }

    /// <summary>Whether home was chosen at launch, so Home's notice names it rather than the default session.</summary>
    internal bool HomeNamed { get; init; }

    internal DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;

    /// <summary>New, Open, Save As, Rename, Home and Clear switch the overlay to their result; the others leave the session as it is.</summary>
    internal static bool Adopts( SessionFileAction action ) =>
        action is not (SessionFileAction.ForgetRecent or SessionFileAction.RestoreRecent or SessionFileAction.Sanitized or SessionFileAction.Info);

    internal SessionOwnership? TakeOwnership( ) => Reservations?.Take( Result.Active?.Path );

    public void Dispose( )
    {
        Reservations?.Dispose( );
        Result.Active?.Value.Dispose( );
    }
}

/// <summary>
/// The session the overlay started with, which the session panel's way home returns to. <paramref name="Named"/> when it was chosen at
/// launch rather than configured; <paramref name="Catalogued"/> when, as a named session file, it is kept in the recent list.
/// </summary>
internal sealed record SessionHome( string Path, bool Named, bool Catalogued );

internal sealed partial class SessionCoordinator
{
    private ImmutableArray<RecentSessionItem> _recentSessions = [];

    /// <summary>Where the session panel's file operation stands; <see cref="Move"/> is its only writer.</summary>
    private SessionFileStage _stage = SessionFileStage.Idle;

    /// <summary>The session file operation whose worker runs.</summary>
    internal OperationId? FileFlight => _stage is SessionFileStage.Running running ? running.Operation : null;

    /// <summary>The controller took the resolved session of the delivery being handed over: the session it opened is adopted.</summary>
    private void AcceptSessionFile( SessionFileAccepted accepted )
    {
        if ( _stage is SessionFileStage.Delivering transfer && transfer.Operation == accepted.Operation && transfer.Delivery.Result.Active is { } active )
        {
            if ( SessionFileDelivery.Adopts( transfer.Delivery.Action ) )
            {
                _persistence.Adopt( active, transfer.Delivery.DamagedCopies );
                _controller.MissingImagesFound( _persistence.MissingImages );
                _failures.Withdraw( FailureKind.SessionSave );
                _controller.RemoveDecision( DecisionKind.SessionUnopened );
                RefreshBackupCondition( );
                RefreshStorageCondition( );
                _switchSaveFailed = transfer.Delivery.Result.SaveError is not null;
                _host.RefreshAssets( );
            }

            _persistence.UpdateDamagedCopies( transfer.Delivery.DamagedCopies );
            ConfigureSessionPanel( transfer.Delivery.Recent );
        }
    }

    /// <summary>A session file operation waits for the save in flight, so the session it works on is saved first.</summary>
    private void RequestSessionFile( SessionFileRequest request )
    {
        if ( _persistence.Saving )
        {
            Move( new SessionFileEvent.Waited( request ) );
        }
        else
        {
            StartSessionFile( request );
        }
    }

    /// <summary>A cancelled operation still waiting for the save in flight ends here; one that runs is cancelled with its worker.</summary>
    internal void CancelSessionFile( OperationId operation ) => Move( new SessionFileEvent.Cancelled( operation ) );

    /// <summary>A waited save ended. Recovery copies may proceed after failure; a stopped daemon starts no file operation.</summary>
    private void ContinueSessionFile( bool saved ) => Move( new SessionFileEvent.SaveEnded( _persistence.Saving, CanContinueSessionFile( saved ) ) );

    private bool CanContinueSessionFile( bool saved )
    {
        if ( _host.Stopped )
        {
            return false;
        }

        return saved || _stage is SessionFileStage.Waiting { Request: { Action: SessionFileAction.SaveAs, SaveOriginal: false } };
    }

    /// <summary>
    /// The only writer of the stage: takes the change, then starts the worker of the request it names or ends that request unstarted, as
    /// the change says.
    /// </summary>
    private void Move( SessionFileEvent change )
    {
        var step = _stage.After( change );
        _stage = step.Next;
        if ( step.Request is not { } request )
        {
            return;
        }

        switch ( step.Work )
        {
            case SessionFileStageWork.Start:
                StartSessionFile( request );

                break;
            case SessionFileStageWork.Cancel:
                _post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.SessionOperationCanceled ) ) );

                break;
            case SessionFileStageWork.GiveUp:
                _post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.CurrentSessionSaveFailed ) ) );

                break;
        }
    }

    /// <summary>
    /// The operation runs from here, so its worker is the one a hide keeps. A start that throws before the worker runs ends the operation
    /// with a failure at once, since no worker will ever report it.
    /// </summary>
    private void StartSessionFile( SessionFileRequest request )
    {
        FileOperationStarted( request.Operation );
        try
        {
            RunSessionFile( request );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Session file operation could not start." );
            FileOperationEnded( request.Operation );
            _post( new ServiceCompleted( request.Operation, request.Fail( WorkerNoticeId.OperationFailed ) ) );
        }
    }

    private void RunSessionFile( SessionFileRequest request )
    {
        var snapshot = _persistence.RetainSnapshot( request.Snapshot );
        var input = new SessionFileInput( request, _persistence.ActivePath, snapshot, _persistence.PendingAssets, _paths.SessionsDirectory,
            new SessionCatalogue( _paths.Catalogue, _persistence.Files ), InitialSession( request ), _persistence.OwnedPath )
        {
            Home = _home,
            StartsNew = _persistence.StartsNew,
            Unused = _persistence.IsUnused( request.Snapshot ),
            Policy = SessionStorePolicy.From( _host.Config ),
            Files = _persistence.Files
        };

        var helper = _sessionPicker( );
        var chooserText = _host.LanguageText.Services.FileChoosers;

        async Task<OperationCompletion<SessionFileDelivery>> Work( CancellationToken stop )
        {
            var selected = input;
            if ( request is { Action: SessionFileAction.Open, Target: null } )
            {
                var choice = await new PortalFileChooser( _logger, chooserText )
                    .OpenSessionAsync( chooserText.OpenSession, stop )
                    .ConfigureAwait( false );

                if ( choice is FileChooserOutcome.Unavailable && helper is not null )
                {
                    choice = await new PickerHelper( )
                        .PickAsync( helper, stop )
                        .ConfigureAwait( false );
                }

                if ( choice is not FileChooserOutcome.Selected file )
                {
                    return choice.Failure is { } error
                        ? new OperationFailure( new OpenSessionFailedNotice( error ) )
                        : OperationCompletion<SessionFileDelivery>.Noted( WorkerNoticeId.OpenSessionCanceled );
                }

                selected = input with { Request = request with { Target = file.Path } };
                await _host.Acquisition( request.Operation )
                    .PixelsAcquired( stop )
                    .ConfigureAwait( false );
            }

            stop.ThrowIfCancellationRequested( );

            return request.Action == SessionFileAction.Sanitized
                ? _imageDecodeSlot.RunLargeWork( stop, ( ) => SessionFileWork.Run( selected, stop ) )
                : SessionFileWork.Run( selected, stop );
        }

        if ( request.Choosing )
        {
            // The worker returns the App's delivery; the owner retypes it as the resolved session its request declares.
            _host.BeginAcquisition( request.Operation, Work, snapshot, _controller.State.Operations.Unmaps( request.Operation, request.Choosing ) );
        }
        else
        {
            _workers.Start( request.Operation, Work, snapshot );
        }
    }

    /// <summary>
    /// The worker of <paramref name="operation"/> starts and runs until it reports. <see cref="StartSessionFile"/> calls it as each start
    /// begins; a test that runs a session file worker itself calls it in its place.
    /// </summary>
    internal void FileOperationStarted( OperationId operation ) => Move( new SessionFileEvent.WorkerStarted( operation ) );

    /// <summary>An operation's worker finished; the session file operation it was no longer runs.</summary>
    internal void FileOperationEnded( OperationId operation ) => Move( new SessionFileEvent.WorkerEnded( operation ) );

    /// <summary>
    /// A session file worker's delivery, retyped as the resolved session its request declares. The session it opened is prepared for
    /// adoption and adopted when the controller accepts it, while the completion is handed over; otherwise the preparation is let go.
    /// </summary>
    internal void Deliver( OperationId operation, OperationCompletion<SessionFileDelivery> delivered )
    {
        using ( delivered )
        {
            if ( !delivered.TryGetValue( out var delivery ) )
            {
                _host.ApplyCompletion( operation, Unresolved( delivered ) );

                return;
            }

            var result = delivery.Result;
            if ( !PrepareSessionAdoption( delivery, operation ) )
            {
                return;
            }

            Move( new SessionFileEvent.Delivered( operation, delivery ) );
            try
            {
                var notice = SessionFailureText.FormatOperation( delivery, _controller.UiText, _host.LanguageText.Sessions );
                _logger.LogInformation( "{Notice}", SessionDiagnosticText.DescribeOperation( delivery ) );
                if ( result.Failure is { } failure )
                {
                    _logger.LogWarning( failure.Exception, "Session file operation failed at {Path}", failure.Path );
                }

                var session = delivery.Action == SessionFileAction.RemoveDamagedCopies ? null : result.Active?.Value.Session;
                _host.ApplyCompletion( operation,
                    OperationCompletion.Of( new SessionFileResolved( session,
                        SessionFileDelivery.Adopts( delivery.Action ) && result.Active is not null, result.Success,
                        notice )
                    {
                        Created = result.Created,
                        RecoveryPath = OpenableRecovery( delivery ),
                        Forgotten = delivery.Forgotten,
                        FailureFeedback = SessionFailureText.FailureFeedback( delivery )
                    } ) );
            }
            finally
            {
                Move( SessionFileEvent.HandedOver );
                _persistence.CancelAdoption( );
            }
        }
    }

    private static string? OpenableRecovery( SessionFileDelivery delivery )
    {
        if ( delivery.Result.Success || delivery.Result.Active?.Path == delivery.RecoveryPath )
        {
            return delivery.RecoveryPath;
        }

        return null;
    }

    private bool PrepareSessionAdoption( SessionFileDelivery delivery, OperationId operation )
    {
        if ( delivery.Result.Active is not { } active || !SessionFileDelivery.Adopts( delivery.Action ) )
        {
            return true;
        }

        try
        {
            _persistence.PrepareAdoption( active.Path, delivery.TakeOwnership( ) );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidOperationException )
        {
            _host.ApplyCompletion( operation, OperationCompletion<SessionFileResolved>.Noted( new SessionNotOpenedNotice( error.Message ) ) );

            return false;
        }
    }

    /// <summary>A session-file worker's failure or notice, retyped for the owner, which expects a resolved session.</summary>
    private static OperationCompletion<SessionFileResolved> Unresolved( OperationCompletion completion )
    {
        if ( completion.Failure is { } failure )
        {
            return failure;
        }

        return OperationCompletion<SessionFileResolved>.Noted( completion.Notice ?? new OperationMessage( completion.Text ) );
    }

    internal void ConfigureSessionPanel( ImmutableArray<RecentSessionItem> recent )
    {
        _recentSessions = recent;
        _controller.ConfigureSessions( SessionPanel( recent, _persistence.SavedAtUtc ) );
    }

    private SessionPanelInfo SessionPanel( ImmutableArray<RecentSessionItem> recent, DateTimeOffset? savedAtUtc ) =>
        new( Path.GetFileNameWithoutExtension( _persistence.ActivePath ), savedAtUtc, Recent: recent, FileOperationsAvailable: true,
            HomeName: _home.Named ? Path.GetFileNameWithoutExtension( _home.Path ) : null, AtHome: _persistence.ActivePath == _home.Path )
        {
            DamagedCopies = _persistence.DamagedCopies,
            ActiveToken = _persistence.ActivePath
        };

    /// <summary>
    /// The session a file action may create: New's, as the configuration gives it; home's, should it never have been saved; and Clear's
    /// empty one, which keeps the tools in use.
    /// </summary>
    private Session? InitialSession( SessionFileRequest request ) => request.Action switch
    {
        SessionFileAction.New => _controller.CreateSession( request.Target! ),
        SessionFileAction.Home => _controller.CreateSession( Path.GetFileNameWithoutExtension( _home.Path ) ),
        SessionFileAction.Clear => _controller.CreateSession( Path.GetFileNameWithoutExtension( _persistence.ActivePath ) ) with
        {
            Tools = request.Snapshot.Tools,
            RecentColors = request.Snapshot.RecentColors
        },
        _ => null
    };
}
