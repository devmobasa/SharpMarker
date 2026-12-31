using Avalonia.Controls;
using Avalonia.Media;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Desktop;

internal sealed partial class PreviewPanel
{
    private readonly IPreviewDialogs _dialogs;

    private readonly Action _quit;

    private readonly TextBlock _drawingStatus = new( ) { TextWrapping = TextWrapping.Wrap };

    private string? _drawingPath;

    private (string? Path, bool HasChanges, HostFilesText Text) _shownDrawingStatus;

    private bool _menuAvailable;

    internal event Action? StateChanged;

    internal string DrawingStatus => _drawingStatus.Text ?? "";

    internal void EnableMenuBar( ) => _menuAvailable = true;

    private void HideControls( )
    {
        if ( _overlay.TryDeferHideControls( ) )
        {
            return;
        }

        if ( _menuAvailable )
        {
            Hide( );
        }
    }

    internal void ShowControls( )
    {
        if ( _overlay.TryDeferShowControls( ) )
        {
            return;
        }

        if ( !_gate.Quitting )
        {
            Show( );
            if ( !_windowed )
            {
                _overlay.Displays.ConfigurePanel( this );
            }

            _metrics.Refresh( );
            Activate( );
        }
    }

    internal void PassThrough( ) => _overlay.ShowOverlay( drawing: false );

    internal Task SaveDrawingAsync( bool saveAs = false ) => RunFileActionAsync( async ( ) => await SaveDrawingCoreAsync( saveAs ) );

    internal async Task OpenDrawingAsync( )
    {
        var opened = false;
        var revealEpoch = _lifecycle.Epoch;
        await RunFileActionAsync( async ( ) =>
        {
            revealEpoch = _lifecycle.Epoch;
            opened = await OpenDrawingCoreAsync( );
        }, skipRestoreOverlay: ( ) => opened );

        if ( opened && _lifecycle.IsCurrent( revealEpoch ) )
        {
            _overlay.ShowOverlay( drawing: true );
        }
    }

    internal Task ExportPngAsync( ) => RunFileActionAsync( ExportPngCoreAsync );

    private async Task QuitCoreAsync( )
    {
        _session.Apply( _session.Controller.PrepareShutdown( ) );
        HideOverlay( );

        // Finish reserves up to half of the 2-second drain budget (1 s) for a recovery copy when the primary save does not land.
        // Always complete Finish before releasing the session file lock.
        _saver.FinishForShutdown( _session.Controller.PersistenceSnapshot, TimeSpan.FromSeconds( RecoveryShutdownTiming.DrainSeconds ) );
        if ( _gate.Quitting )
        {
            return;
        }

        await CloseWindowsCompanionAsync( ); // Keep the default session file's lease until Settings closes.
        await CloseRecoveryAsync( forQuit: true );
        await SettingsSaved;
        await RecordingShutdownPolicy.WaitForShutdownAsync( _session, _session.ShutdownRecordingAsync( ), _overlay.Time );
        Dispose( );
        _quit( );
    }

    private async Task RunFileActionAsync( Func<Task> action, bool quitting = false, Func<bool>? skipRestoreOverlay = null )
    {
        var recording = _session.Controller.State.Recording is RecordingPhase.Starting or RecordingPhase.Recording or RecordingPhase.Finishing;
        if ( _gate.Busy || _gate.Quitting || !quitting && (recording || _canvas.RefuseTourFileAction( ) || _canvas.RefuseFileActionDuringPaste( )) )
        {
            return;
        }

        IDisposable? overlay = null;
        var finishBeforePrompt = recording && _session.HasChanges;
        var restoreOverlay = !quitting && _overlay.IsVisible;
        var revealEpoch = _lifecycle.Epoch;
        var dialogOpen = false;
        var rehideControls = false;
        _gate.BeginBusy( );

        try
        {
            if ( finishBeforePrompt )
            {
                _canvas.CancelInput( );
                finishBeforePrompt = await RecordingShutdownPolicy.SaveBeforePromptAsync( _session, _overlay.Time );
            }

            if ( quitting )
            {
                overlay = SuppressAcquisition( );
            }
            else
            {
                HideOverlay( );
            }

            if ( (!recording || finishBeforePrompt) && _overlay.CaptureControlsReleased is { } released )
            {
                await released;
            }

            if ( _gate.Quitting )
            {
                return;
            }

            if ( !quitting )
            {
                revealEpoch = _lifecycle.Epoch;
                rehideControls = BeginDialogControls( );
                dialogOpen = true;
            }

            await action( );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            _status.Set( PreviewFileIO.Describe( error, _session.Controller.UiText ) );
            _session.Links.Failures.Report( PreviewFailureNames.FileAction, error );
        }
        finally
        {
            using var suppressedOverlay = overlay;
            _gate.EndBusy( );

            if ( !_gate.Quitting )
            {
                if ( dialogOpen )
                {
                    EndDialogControls( rehideControls );
                }

                UpdateDrawingStatus( );
                _saver.Observe( );
                if ( ShouldRestoreOverlay( restoreOverlay, rehideControls, revealEpoch, skipRestoreOverlay ) )
                {
                    _overlay.ShowLastMode( );
                }
            }
        }
    }

    private bool ShouldRestoreOverlay( bool restoreOverlay, bool rehideControls, long revealEpoch, Func<bool>? skipRestoreOverlay )
    {
        return restoreOverlay && rehideControls && _menuAvailable && _gate.QuitRequest is null &&
            _lifecycle.IsCurrent( revealEpoch ) && skipRestoreOverlay?.Invoke( ) != true;
    }

    private bool BeginDialogControls( )
    {
        var wasVisible = _overlay.ControlsVisibleOrDeferred;
        ShowControls( );
        SetDialogMode( active: true );

        return !wasVisible;
    }

    private void EndDialogControls( bool rehide )
    {
        if ( _gate.Quitting )
        {
            return;
        }

        SetDialogMode( active: false );
        if ( rehide && _menuAvailable )
        {
            HideControls( );
        }
    }

    private void SetDialogMode( bool active )
    {
        if ( !_windowed && IsVisible )
        {
            _overlay.Displays.SetPanelDialogMode( this, active );
        }
    }

    private async Task<bool> SaveDrawingCoreAsync( bool saveAs )
    {
        string? chosenPath = null;
        if ( saveAs || _drawingPath is null )
        {
            chosenPath = await _dialogs.SaveFileAsync( this, FilesText.SaveDrawing, PreviewSessionFileNames.Extension,
                Path.ChangeExtension( SuggestedDrawingPath( ), PreviewSessionFileNames.Extension ) );

            if ( chosenPath is null || _gate.Quitting )
            {
                return false;
            }
        }

        var result = await SaveSessionSnapshotAsync( _session.Snapshot, explicitFile: true, chosenPath, saveAs );
        if ( !result.Saved || _gate.Quitting )
        {
            if ( !_gate.Quitting && result.Failure is { } failure )
            {
                _status.Set( failure );
            }

            return false;
        }

        _status.Set( FilesText.DrawingSaved );

        return true;
    }

    private async Task<bool> OpenDrawingCoreAsync( )
    {
        var path = await _dialogs.OpenDrawingAsync( this );
        if ( path is null || _gate.Quitting )
        {
            return false;
        }

        var decision = await ResolveUnsavedDrawingAsync( );
        if ( decision == UnsavedDecision.Cancel || _gate.Quitting )
        {
            return false;
        }

        await _saver.WaitForSaveAsync( );
        await _sessionWriter.WaitAsync( );
        try
        {
            var files = SessionFiles;
            using var snapshot = _saver.Capture( _session.Snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var work = files.Prepare( snapshot, SessionFileAction.Open, path, null, policy, CancellationToken.None,
                sourceOwned: _saver.OwnsPath( files.ActivePath ) );
            using var delivery = await Task.Run( work );
            if ( _gate.Quitting )
            {
                return false;
            }

            delivery.RequirePublished( );
            _canvas.CancelInput( );
            _session.Restore( _recovery.WithRestoreTools( delivery.Result.Active!.Value.Session ) );
            AcceptSessionFile( delivery );
        }
        finally
        {
            _sessionWriter.Release( );
        }

        _status.Set( FilesText.DrawingOpened );

        return true;
    }

    private async Task ExportPngCoreAsync( )
    {
        var path = await _dialogs.SaveFileAsync( this, FilesText.ExportPng, PreviewDrawingFiles.PngExtension, SuggestedPngPath( ) );
        if ( PreviewChosenFile.Of( path ) is not { } chosen || _gate.Quitting )
        {
            return;
        }

        var snapshot = _session.Snapshot;
        var (viewport, scale) = ExportGeometry( );
        var antialiasing = _session.Controller.Antialiasing;
        using var assets = _session.CaptureAssets( snapshot );
        await Task.Run( ( ) =>
        {
            var bytes = PreviewDrawingFiles.RenderPng( snapshot, viewport, scale, id => assets.Read( id, CancellationToken.None ), antialiasing );
            new PreviewVectorFiles( PreviewDrawingFiles.PngFiles ).Save( chosen, [bytes], false, CancellationToken.None );
        } );
        if ( !_gate.Quitting )
        {
            _status.Set( FilesText.PngExported );
        }
    }

    private string SuggestedPngPath( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return Path.ChangeExtension( SuggestedDrawingPath( ), PreviewDrawingFiles.PngExtension );
        }

        var snapshot = _session.Snapshot;
        var capture = _session.Controller.State.Config.Capture;
        var name = PreviewExportService.Name( snapshot, snapshot.Document.ActiveScene );
        var filename = CaptureFilename.Format( capture.FilenameTemplate, name, DateTimeOffset.Now ) + "." + PreviewDrawingFiles.PngExtension;
        try
        {
            var directory = PreviewExportService.ResolveDirectory( capture.ScreenshotDirectory, PreviewExportService.UserHome( ) );

            return Path.Combine( directory, filename );
        }
        catch ( Exception error ) when ( error is ArgumentException or PathTooLongException )
        {
            return filename;
        }
    }

    private async Task<UnsavedDecision> ResolveUnsavedDrawingAsync( )
    {
        if ( !_session.HasChanges )
        {
            return UnsavedDecision.Save;
        }

        var decision = await _dialogs.ConfirmUnsavedAsync( this );
        if ( _gate.Quitting || decision == UnsavedDecision.Save && _session.HasChanges && !await SaveDrawingCoreAsync( saveAs: false ) )
        {
            return UnsavedDecision.Cancel;
        }

        return decision;
    }

    private string SuggestedDrawingPath( ) => _drawingPath ?? DefaultDrawingName;

    internal (Viewport Viewport, float Scale) ExportGeometry( )
    {
        RefreshDisplays( );
        var viewport = _session.Controller.State.Viewport;
        if ( !_windowed && _overlay.SelectedDisplay is { } screen )
        {
            var scale = ( float ) screen.BackingScale;
            var size = new Size2( ( float ) screen.LogicalSize.Width, ( float ) screen.LogicalSize.Height );

            return (viewport with { Size = size }, scale);
        }

        if ( !_windowed )
        {
            throw new InvalidOperationException( "No selected display is available for PNG export." );
        }

        return (viewport, _session.Scale);
    }

    private void UpdateDrawingStatus( )
    {
        var path = _drawingPath;
        if ( path is null && OperatingSystem.IsWindows( ) && _sessionFiles is { ResolvedDefaultPath: { } configured } files &&
             !SessionStore.PathComparer.Equals( configured, files.Paths.DefaultSession ) )
        {
            path = configured;
        }

        var hasChanges = _session.HasChanges;
        var text = FilesText;
        if ( string.Equals( path, _shownDrawingStatus.Path, StringComparison.Ordinal ) &&
             hasChanges == _shownDrawingStatus.HasChanges &&
             ReferenceEquals( text, _shownDrawingStatus.Text ) )
        {
            return;
        }

        _shownDrawingStatus = (path, hasChanges, text);
        var name = path is null ? text.UntitledDrawing : Path.GetFileName( path );
        _drawingStatus.Text = hasChanges ? text.UnsavedChanges( name ) : text.NoUnsavedChanges( name );
    }

    private HostFilesText FilesText => _session.Controller.UiText.HostFiles;

    private const string DefaultDrawingName = "Drawing." + PreviewSessionFileNames.Extension;
}
