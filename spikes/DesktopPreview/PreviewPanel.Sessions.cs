using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private PreviewSessionFiles? _sessionFiles;

    private readonly SemaphoreSlim _sessionWriter = new( 1 );

    private readonly Dictionary<OperationId, PreviewSessionFileDelivery> _sessionTransfers = [];

    private PreviewSessionFiles SessionFiles =>
        PreviewSessionFiles.RequireProfile( _profileAvailable, ref _sessionFiles, StateDirectory, ( ) => _session.ImageAssets );

    private Task _sessionWork = Task.CompletedTask;

    internal Task SessionWork => _sessionWork;

    private void SessionEffect( Effect effect )
    {
        switch ( effect )
        {
            case SaveSession save:
                TrackSessionWork( SaveSessionEffectAsync( save.Snapshot ) );

                break;
            case SessionFileRequest request:
                TrackSessionWork( RunSessionRequestAsync( request ) );

                break;
            case SessionFileAccepted accepted:
                if ( _sessionTransfers.TryGetValue( accepted.Operation, out var transfer ) )
                {
                    AcceptSessionFile( transfer );
                }

                break;
        }
    }

    private bool HasRecoveredNamedDrawing => _sessionFiles is { IsRecoveredNamed: true };

    private async Task SaveSessionEffectAsync( Session snapshot, bool automatic = false )
    {
        if ( !_session.Controller.State.Config.Session.Save || _quitting || !_profileAvailable )
        {
            return;
        }

        try
        {
            if ( HasRecoveredNamedDrawing )
            {
                if ( !automatic )
                {
                    await _recovery.SaveReopenedDrawingAsync( ( ) => SaveDrawingCoreAsync( saveAs: false ) );
                }

                return;
            }

            var saved = await SaveSessionSnapshotAsync( snapshot );
            if ( !saved )
            {
                _autosave.Failed( );
            }
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            _autosave.Failed( );
            if ( !_quitting )
            {
                _session.Controller.Tell( "Could not save the session: " + error.Message );
            }
        }
    }

    private async Task<bool> SaveSessionSnapshotAsync( Session snapshot, string? drawingPath = null, bool saveAs = false )
    {
        var path = drawingPath ?? SessionFiles.ActivePath;

        await _sessionWriter.WaitAsync( );
        try
        {
            if ( _quitting )
            {
                return false;
            }

            var files = SessionFiles;
            using var retained = files.Capture( snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var work = files.Prepare( retained, null, path, null, policy, CancellationToken.None, saveAs: saveAs );
            using var delivery = await Task.Run( work );
            if ( _quitting )
            {
                return false;
            }

            RequirePublished( delivery );
            files.Adopt( delivery );
            _session.ImagesPersisted( delivery.Result.Active!.Value );
            if ( files.ShouldAdoptDrawingPath( _drawingPath, explicitFile: drawingPath is not null ) )
            {
                _drawingPath = delivery.DrawingPathAfter( _drawingPath, files.DefaultPath );

                if ( delivery.Result.Success )
                {
                    if ( drawingPath is not null || delivery.Result.ConflictCopy )
                    {
                        _session.Controller.AdoptSavedIdentity( snapshot.Info.Id, delivery.Result.Active!.Value.Session.Info );
                    }

                    _session.MarkSaved( snapshot );
                }
            }

            ConfigureSessionPanel( delivery );
            if ( delivery.Result.Success )
            {
                _autosave.Saved( snapshot );
            }

            return delivery.Result.Success;
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    private async Task RunSessionRequestAsync( SessionFileRequest request )
    {
        var flight = new SessionFileFlight( request );
        try
        {
            await _session.RunOperation( request, stop => PrepareSessionRequestAsync( flight, stop ), suppress: NeedsReplacementDecision( request.Action ) );
            if ( flight.Transfer is { Accepted: true, Adopt: true } && !_quitting )
            {
                await FlushRecoveryAsync( discardCurrentDrawing: flight.DiscardPrevious && flight.Transfer.Result.Success );
            }
        }
        finally
        {
            if ( _sessionTransfers.TryGetValue( request.Operation, out var current ) && ReferenceEquals( current, flight.Transfer ) )
            {
                _sessionTransfers.Remove( request.Operation );
            }

            flight.Transfer?.Dispose( );
        }
    }

    private async Task<OperationCompletion> PrepareSessionRequestAsync( SessionFileFlight flight, CancellationToken stop )
    {
        var request = flight.Request;
        if ( _busy || _quitting )
        {
            return request.Fail( "Finish the current file action first." );
        }

        BeginBusy( );
        try
        {
            var target = request.Action == SessionFileAction.Clear ? SessionFiles.ActivePath : request.Target;
            if ( request.Action == SessionFileAction.Open && target is null )
            {
                ShowControls( );
                SetDialogMode( true );
                target = await _dialogs.OpenDrawingAsync( this );
                if ( target is null )
                {
                    return request.Fail( "Open session canceled." );
                }
            }

            stop.ThrowIfCancellationRequested( );
            if ( NeedsReplacementDecision( request.Action ) )
            {
                if ( _session.HasChanges )
                {
                    ShowControls( );
                    SetDialogMode( true );
                }

                var decision = await ResolveUnsavedDrawingAsync( );
                if ( decision == UnsavedDecision.Cancel )
                {
                    return request.Fail( "Session action canceled." );
                }

                flight.DiscardPrevious = decision == UnsavedDecision.Discard;
            }

            return await RunSessionFileWorkerAsync( flight, target, stop );
        }
        finally
        {
            SetDialogMode( false );
            EndBusy( );
        }
    }

    private async Task<OperationCompletion> RunSessionFileWorkerAsync( SessionFileFlight flight, string? target, CancellationToken stop )
    {
        await _sessionWriter.WaitAsync( stop );
        try
        {
            stop.ThrowIfCancellationRequested( );
            var request = flight.Request;
            var files = SessionFiles;

            // Both the prompt and a save ahead of this worker can adopt a conflict copy.
            if ( request.Action == SessionFileAction.Clear && files.ClearRefusal( target, _drawingPath ) is { } refusal )
            {
                return request.Fail( refusal );
            }

            using var retained = files.Capture( request.Snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var initial = InitialSession( request, target );
            var work = files.Prepare( retained, request.Action, target, initial, policy, stop, request.Canvas, request.DamagedCopies );
            var transfer = await Task.Run( work, stop );
            flight.Transfer = transfer;
            stop.ThrowIfCancellationRequested( );
            _sessionTransfers[request.Operation] = transfer;

            var result = transfer.Result;
            var adopts = AdoptsSession( request.Action ) && result.Active is not null;
            var notice = transfer.Notice( _session.Controller.UiText );
            var session = request.Action == SessionFileAction.RemoveDamagedCopies ? null : result.Active?.Value.Session;

            return OperationCompletion.Of( new SessionFileResolved( session, adopts, IsSuccessful( request.Action, result ),
                notice )
            { Created = result.Created } );
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    private static bool NeedsReplacementDecision( SessionFileAction action ) =>
        action is SessionFileAction.New or SessionFileAction.Open or SessionFileAction.Home or SessionFileAction.Clear;

    private Session? InitialSession( SessionFileRequest request, string? target ) => request.Action switch
    {
        SessionFileAction.New => _session.Controller.CreateSession( target! ),
        SessionFileAction.Home => _session.Controller.CreateSession( "Default" ),
        SessionFileAction.Clear => _session.Controller.CreateSession( _session.Snapshot.Info.Name ) with
        {
            Tools = request.Snapshot.Tools,
            RecentColors = request.Snapshot.RecentColors
        },
        _ => null
    };

    private static bool AdoptsSession( SessionFileAction action ) =>
        action is not (SessionFileAction.ForgetRecent or SessionFileAction.Info or SessionFileAction.Sanitized);

    private static bool IsSuccessful( SessionFileAction action, SessionOperationResult result ) =>
        result.Success || action is SessionFileAction.ForgetRecent or SessionFileAction.Info && result.Error is null;

    private void AcceptSessionFile( PreviewSessionFileDelivery transfer )
    {
        transfer.Accepted = true;
        if ( transfer.Result.Active is { } active && transfer.Adopt )
        {
            SessionFiles.Adopt( transfer );
            _session.ImagesPersisted( active.Value );
            _drawingPath = transfer.DrawingPathAfter( _drawingPath, SessionFiles.DefaultPath );

            if ( transfer.Result.Success )
            {
                _session.MarkSaved( _session.Snapshot );
            }
        }

        ConfigureSessionPanel( transfer );
        UpdateDrawingStatus( );
        _recovery.Schedule( );
    }

    private void ConfigureSessionPanel( PreviewSessionFileDelivery transfer )
    {
        var name = Path.GetFileNameWithoutExtension( _drawingPath ?? SessionFiles.ActivePath );
        _session.Controller.ConfigureSessions( transfer.PanelInfo( name, SessionFiles.AtDefault ) );
    }

    private static void RequirePublished( PreviewSessionFileDelivery delivery )
    {
        if ( delivery.Result.Active is null )
        {
            throw new IOException( delivery.SessionNotice( ) );
        }
    }

    private void RetireSessionFiles( )
    {
        var files = _sessionFiles;
        _sessionFiles = null;
        if ( files is not null )
        {
            _ = RetireSessionFilesAsync( files );
        }
    }

    private async Task RetireSessionFilesAsync( PreviewSessionFiles files )
    {
        await _sessionWriter.WaitAsync( );
        try
        {
            files.Dispose( );
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    private sealed class SessionFileFlight( SessionFileRequest request )
    {
        internal SessionFileRequest Request { get; } = request;

        internal PreviewSessionFileDelivery? Transfer { get; set; }

        internal bool DiscardPrevious { get; set; }
    }
}

internal static class PreviewSessionFileNames
{
    internal const string Extension = "wayscriber";

    internal const string ParentDirectory = "..";
}
