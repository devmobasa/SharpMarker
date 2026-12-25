using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel : IPreviewSessionSaverHost
{
    private readonly PreviewSessionSaver _saver;

    private PreviewSessionFiles? _sessionFiles;

    private readonly SemaphoreSlim _sessionWriter = new( 1 );

    private SessionFileFlight? _sessionFlight;

    private PreviewSessionFiles SessionFiles =>
        PreviewSessionFiles.RequireProfile( _profileAvailable, ref _sessionFiles, StateDirectory, ( ) => _session.ImageAssets );

    internal Task SessionWork => _saver.SessionWork;

    bool IPreviewSessionSaverHost.Quitting => _gate.Quitting;

    bool IPreviewSessionSaverHost.ProfileAvailable => _profileAvailable;

    string IPreviewSessionSaverHost.StateDirectory => StateDirectory;

    PreviewSessionFiles IPreviewSessionSaverHost.SessionFiles => SessionFiles;

    PreviewSessionFiles? IPreviewSessionSaverHost.CurrentSessionFiles => _sessionFiles;

    void IPreviewSessionSaverHost.OnSaveAccepted( Session savedSnapshot, SessionOperationResult result, ImmutableArray<RecentSessionItem> recent,
        DamagedSessionCopies damagedCopies, bool explicitFile, Guid drawingId, SessionInfo savedInfo )
    {
        var files = SessionFiles;
        if ( files.ShouldAdoptDrawingPath( _drawingPath, explicitFile ) )
        {
            _drawingPath = PreviewSessionFiles.DrawingPathAfter( result.Active?.Path, _drawingPath, files.DefaultPath );
            if ( result.Success && (explicitFile || result.ConflictCopy) )
            {
                _session.Controller.AdoptSavedIdentity( drawingId, savedInfo );
            }

            if ( result.Success )
            {
                _session.MarkSaved( savedSnapshot );
            }
        }

        ConfigureSessionPanel( result.Active?.Value.SavedAtUtc, result.Active?.Value.AssetBytes, recent, damagedCopies );
        UpdateDrawingStatus( );
    }

    private void SessionEffect( Effect effect )
    {
        switch ( effect )
        {
            case SaveSession save:
                TrackSessionWork( SaveSessionEffectAsync( save.Snapshot ) );

                break;
            case SessionFileRequest request when _gate.Busy || _gate.Quitting:
                // Refuse before either the replacement or the file chooser hides the drawing.
                using ( var failure = request.Fail( "Finish the current file action first." ) )
                {
                    _session.Handle( new Completed( _session.Now, request.Operation, failure ) );
                }

                break;
            case SessionFileRequest request:
                TrackSessionWork( RunSessionRequestAsync( request ) );

                break;
            case SessionFileAccepted accepted:
                if ( _sessionFlight?.Request.Operation == accepted.Operation && _sessionFlight.Transfer is { } transfer )
                {
                    AcceptSessionFile( transfer );
                }

                break;
        }
    }

    private bool HasRecoveredNamedDrawing => _sessionFiles is { IsRecoveredNamed: true };

    private async Task SaveSessionEffectAsync( Session snapshot, bool automatic = false )
    {
        if ( !_session.Controller.State.Config.Session.Save || _gate.Quitting || !_profileAvailable )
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

            await SaveSessionSnapshotAsync( snapshot, force: !automatic );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            if ( !_gate.Quitting )
            {
                _session.Controller.Tell( "Could not save the session: " + error.Message );
            }
        }
    }

    private async Task<SaveOutcome> SaveSessionSnapshotAsync( Session snapshot, bool explicitFile = false, string? chosenPath = null,
        bool saveAs = false, bool force = false )
    {
        var files = SessionFiles;
        var controller = _session.Controller;
        var generation = files.DrawingGeneration;
        var pending = _sessionFlight;

        bool IsCurrentDrawing( ) => !_gate.Quitting && ReferenceEquals( controller, _session.Controller ) && generation == files.DrawingGeneration;

        if ( files.IsActiveSave( chosenPath, saveAs ) )
        {
            if ( _sessionFlight is not null )
            {
                await _sessionWriter.WaitAsync( );
                _sessionWriter.Release( );
            }

            if ( !IsCurrentDrawing( ) )
            {
                return new( Saved: false, Failure: null );
            }

            // Save As and Rename can already have published this exact snapshot under the new name.
            if ( !explicitFile && pending?.HasSaved( snapshot ) == true )
            {
                return new( Saved: true, Failure: null );
            }

            return await _saver.SaveAsync( snapshot, explicitFile, force );
        }

        // Only a picker fixes a destination. Otherwise Prepare snapshots the current path with its revision.
        // Save As / Rename / recovered named drawings still run through PreviewSessionFiles.
        await _saver.WaitForSaveAsync( );
        await _sessionWriter.WaitAsync( );
        try
        {
            if ( !IsCurrentDrawing( ) )
            {
                return new( Saved: false, Failure: null );
            }

            if ( !explicitFile && pending?.HasSaved( snapshot ) == true )
            {
                return new( Saved: true, Failure: null );
            }

            var saved = await _saver.SaveViaFilesAsync( snapshot, chosenPath, saveAs, explicitFile, IsCurrentDrawing );

            return new( saved, Failure: null );
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    private async Task RunSessionRequestAsync( SessionFileRequest request )
    {
        var flight = new SessionFileFlight( request );
        using var overlay = flight.ReplacesDrawing ? SuppressAcquisition( ) : null;

        try
        {
            await _session.RunOperation( request, stop => PrepareSessionRequestAsync( flight, stop ) );
            if ( flight.Transfer is { Accepted: true, Adopt: true } && !_gate.Quitting )
            {
                await FlushRecoveryAsync( discardCurrentDrawing: flight.DiscardPrevious && flight.Transfer.Result.Success );
            }
        }
        finally
        {
            // Until the controller handles the result, the old drawing and file are still visible to queued saves and Quit.
            if ( flight.Transfer is { } transfer )
            {
                try
                {
                    _sessionFlight = null;
                    transfer.Dispose( );
                }
                finally
                {
                    _sessionWriter.Release( );
                    _gate.EndBusy( );
                }
            }

            // Quit waits for EndBusy. Keep ink hidden until it closes the panel or the user cancels.
            if ( overlay is not null && _gate.QuitRequest is { IsCompleted: false } quit )
            {
                await quit;
            }
        }
    }

    private async Task<OperationCompletion> PrepareSessionRequestAsync( SessionFileFlight flight, CancellationToken stop )
    {
        _gate.BeginBusy( );
        _sessionFlight = flight;

        try
        {
            var request = flight.Request;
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
            if ( flight.ReplacesDrawing )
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
            if ( flight.Transfer is null )
            {
                _sessionFlight = null;
                _gate.EndBusy( );
            }
        }
    }

    private async Task<OperationCompletion> RunSessionFileWorkerAsync( SessionFileFlight flight, string? target, CancellationToken stop )
    {
        await _saver.WaitForSaveAsync( );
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

            using var retained = _saver.Capture( request.Snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var initial = flight.InitialSession( _session, target );
            var work = files.Prepare( retained, request.Action, target, initial, policy, stop, request.Canvas, request.DamagedCopies,
                sourceOwned: _saver.OwnsPath( files.ActivePath ) );
            var transfer = await Task.Run( work, stop );
            flight.Transfer = transfer;
            stop.ThrowIfCancellationRequested( );

            return transfer.Completion( _session.Controller.UiText );
        }
        finally
        {
            if ( flight.Transfer is null )
            {
                _sessionWriter.Release( );
            }
        }
    }

    private void AcceptSessionFile( PreviewSessionFileDelivery transfer )
    {
        transfer.Accepted = true;
        if ( transfer.Result.Active is { } active && transfer.Adopt )
        {
            AdoptDelivery( transfer, PreviewSessionFiles.ReplacesDrawing( transfer.Action ) );
            _session.ImagesPersisted( active.Value );
            _drawingPath = transfer.DrawingPathAfter( _drawingPath, SessionFiles.DefaultPath );

            if ( transfer.Result.Success )
            {
                _session.MarkSaved( _session.Snapshot );
            }

            _saver.ClearUnopenedSession( );
            _saver.RefreshBackupCondition( );
        }

        ConfigureSessionPanel( transfer );
        UpdateDrawingStatus( );
        _recovery.Schedule( );
    }

    private void AdoptDelivery( PreviewSessionFileDelivery delivery, bool replacesDrawing ) =>
        _saver.AdoptDelivery( delivery, replacesDrawing );

    private void ConfigureSessionPanel( PreviewSessionFileDelivery transfer ) =>
        ConfigureSessionPanel( transfer.Result.Active?.Value.SavedAtUtc, transfer.Result.Active?.Value.AssetBytes,
            transfer.Recent, transfer.DamagedCopies );

    private void ConfigureSessionPanel( DateTimeOffset? savedAtUtc, long? assetBytes, ImmutableArray<RecentSessionItem> recent,
        DamagedSessionCopies damagedCopies )
    {
        _saver.ConfigureSessionPanel( _drawingPath, savedAtUtc, assetBytes, recent, damagedCopies );
    }

    private void RetireSessionFiles( )
    {
        var files = _sessionFiles;
        _sessionFiles = null;
        _saver.Dispose( );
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
}

internal sealed class SessionFileFlight( SessionFileRequest request )
{
    internal SessionFileRequest Request { get; } = request;

    internal PreviewSessionFileDelivery? Transfer { get; set; }

    internal bool DiscardPrevious { get; set; }

    internal bool ReplacesDrawing => PreviewSessionFiles.ReplacesDrawing( Request.Action );

    internal Session? InitialSession( PreviewSession session, string? target ) => Request.Action switch
    {
        SessionFileAction.New => session.Controller.CreateSession( target! ),
        SessionFileAction.Home => session.Controller.CreateSession( "Default" ),
        SessionFileAction.Clear => session.Controller.CreateSession( session.Snapshot.Info.Name ) with
        {
            Tools = Request.Snapshot.Tools,
            RecentColors = Request.Snapshot.RecentColors
        },
        _ => null
    };

    internal bool HasSaved( Session snapshot ) =>
        Request.Action is SessionFileAction.SaveAs or SessionFileAction.Rename &&
        Transfer is { Accepted: true, Result.Success: true } && ReferenceEquals( Request.Snapshot, snapshot );
}

internal static class PreviewSessionFileNames
{
    internal const string Extension = "wayscriber";

    internal const string ParentDirectory = "..";
}
