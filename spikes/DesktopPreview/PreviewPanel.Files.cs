using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel
{
    private readonly IPreviewDialogs _dialogs;

    private readonly Action _quit;

    private readonly TextBlock _drawingStatus = new( ) { TextWrapping = TextWrapping.Wrap };

    private string? _drawingPath;

    private bool _menuAvailable;

    internal event Action? StateChanged;

    internal string DrawingStatus => _drawingStatus.Text ?? "";

    internal void EnableMenuBar( ) => _menuAvailable = true;

    private void HideControls( )
    {
        if ( _captureControls is { } suppression )
        {
            suppression.Restore = false;

            return;
        }

        if ( _menuAvailable )
        {
            Hide( );
        }
    }

    internal void ShowControls( )
    {
        if ( _captureControls is { } suppression )
        {
            suppression.Restore = true;
            suppression.Epoch = _lifecycle.Epoch;

            return;
        }

        if ( !_quitting )
        {
            Show( );
            _metrics.Refresh( );
            Activate( );
        }
    }

    internal void PassThrough( ) => ShowOverlay( drawing: false );

    internal Task SaveDrawingAsync( bool saveAs = false ) => RunFileActionAsync( async ( ) => await SaveDrawingCoreAsync( saveAs ), changesSession: saveAs );

    internal async Task OpenDrawingAsync( )
    {
        var opened = false;
        var revealEpoch = _lifecycle.Epoch;
        await RunFileActionAsync( async ( ) =>
        {
            revealEpoch = _lifecycle.Epoch;
            opened = await OpenDrawingCoreAsync( );
        }, changesSession: true );

        if ( opened && _lifecycle.IsCurrent( revealEpoch ) )
        {
            ShowOverlay( drawing: true );
        }
    }

    internal Task ExportPngAsync( ) => RunFileActionAsync( ExportPngCoreAsync );

    private async Task QuitCoreAsync( )
    {
        _session.Apply( _session.Controller.PrepareShutdown( ) );

        var decision = await ResolveUnsavedDrawingAsync( );
        if ( decision == UnsavedDecision.Cancel || _quitting )
        {
            return;
        }

        HideOverlay( );

        await _recovery.RetainForQuitAsync( decision );
        if ( _quitting )
        {
            return;
        }

        await CloseWindowsCompanionAsync( ); // Keep the default session file's lease until Settings closes.
        await CloseRecoveryAsync( forQuit: true );
        await SettingsSaved;
        await RecordingShutdownPolicy.WaitForShutdownAsync( _session, _session.ShutdownRecordingAsync( ), _readinessTime );
        Dispose( );
        _quit( );
    }

    private async Task RunFileActionAsync( Func<Task> action, bool quitting = false, bool changesSession = false )
    {
        var recording = _session.Controller.State.Recording is RecordingPhase.Starting or RecordingPhase.Recording or RecordingPhase.Finishing;
        if ( _busy || _quitting || !quitting && (recording || _canvas.RefuseTourFileAction( )) || changesSession && _canvas.RefuseSessionChangeDuringPaste( ) )
        {
            return;
        }

        IDisposable? overlay = null;
        var finishBeforePrompt = recording && _session.HasChanges;
        BeginBusy( );

        try
        {
            if ( finishBeforePrompt )
            {
                _canvas.CancelInput( );
                finishBeforePrompt = await RecordingShutdownPolicy.SaveBeforePromptAsync( _session, _readinessTime );
            }

            if ( quitting )
            {
                overlay = SuppressAcquisition( );
            }
            else
            {
                HideOverlay( );
            }

            if ( (!recording || finishBeforePrompt) && _captureControls is { } suppression )
            {
                await suppression.Released.Task;
            }

            if ( _quitting )
            {
                return;
            }

            ShowControls( );
            SetDialogMode( active: true );
            await action( );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            _status.Text = PreviewFileIO.Describe( error, _session.Controller.UiText );
            _session.Links.Failures.Report( PreviewFailureNames.FileAction, error );
        }
        finally
        {
            using var suppressedOverlay = overlay;
            EndBusy( );

            if ( !_quitting )
            {
                SetDialogMode( active: false );
                UpdateDrawingStatus( );
                _recovery.Schedule( );
            }
        }
    }

    private void SetDialogMode( bool active )
    {
        if ( !_windowed )
        {
            _displayHost.SetPanelDialogMode( this, active );
        }
    }

    private async Task<bool> SaveDrawingCoreAsync( bool saveAs )
    {
        string? chosenPath = null;
        if ( saveAs || _drawingPath is null )
        {
            chosenPath = await _dialogs.SaveFileAsync( this, FilesText.SaveDrawing, PreviewSessionFileNames.Extension,
                Path.ChangeExtension( SuggestedDrawingPath( ), PreviewSessionFileNames.Extension ) );

            if ( chosenPath is null || _quitting )
            {
                return false;
            }
        }

        var saved = await SaveSessionSnapshotAsync( _session.Snapshot, explicitFile: true, chosenPath, saveAs );
        if ( !saved || _quitting )
        {
            return false;
        }

        _status.Text = FilesText.DrawingSaved;
        await FlushRecoveryAsync( );

        return true;
    }

    private async Task<bool> OpenDrawingCoreAsync( )
    {
        var path = await _dialogs.OpenDrawingAsync( this );
        if ( path is null || _quitting )
        {
            return false;
        }

        var decision = await ResolveUnsavedDrawingAsync( );
        if ( decision == UnsavedDecision.Cancel || _quitting )
        {
            return false;
        }

        await _sessionWriter.WaitAsync( );
        try
        {
            var files = SessionFiles;
            using var snapshot = files.Capture( _session.Snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var work = files.Prepare( snapshot, SessionFileAction.Open, path, null, policy, CancellationToken.None );
            using var delivery = await Task.Run( work );
            if ( _quitting )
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

        _status.Text = FilesText.DrawingOpened;
        await FlushRecoveryAsync( discardCurrentDrawing: decision == UnsavedDecision.Discard );

        return true;
    }

    private async Task ExportPngCoreAsync( )
    {
        var path = await _dialogs.SaveFileAsync( this, FilesText.ExportPng, PreviewDrawingFiles.PngExtension, SuggestedPngPath( ) );
        if ( PreviewChosenFile.Of( path ) is not { } chosen || _quitting )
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
        if ( !_quitting )
        {
            _status.Text = FilesText.PngExported;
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
        if ( _quitting || decision == UnsavedDecision.Save && _session.HasChanges && !await SaveDrawingCoreAsync( saveAs: false ) )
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
        if ( !_windowed && _screen is { } screen )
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

        var name = path is null ? FilesText.UntitledDrawing : Path.GetFileName( path );
        _drawingStatus.Text = _session.HasChanges ? FilesText.UnsavedChanges( name ) : FilesText.NoUnsavedChanges( name );
    }

    private HostFilesText FilesText => _session.Controller.UiText.HostFiles;

    private const string DefaultDrawingName = "Drawing." + PreviewSessionFileNames.Extension;
}
