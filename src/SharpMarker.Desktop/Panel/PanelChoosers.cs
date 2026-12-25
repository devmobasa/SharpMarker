using Avalonia.Controls;

namespace SharpMarker.Desktop;

internal interface IPreviewImagePicker
{
    Task<string?> OpenImageAsync( Window owner );
}

internal interface IPreviewPdfPicker
{
    Task<string?> OpenPdfAsync( Window owner );
}

internal sealed class PanelChoosers
{
    private readonly Window _owner;

    private readonly PreviewSession _session;

    private readonly IPreviewDialogs _dialogs;

    private readonly PanelGate _gate;

    private readonly IPreviewDisplays _displays;

    private readonly Func<PreviewDisplay?> _currentScreen;

    private readonly Func<IDisposable> _suppressCaptureControls;

    private readonly Action _showControls;

    private readonly Action<bool> _setDialogMode;

    internal PanelChoosers( Window owner, PreviewSession session, IPreviewDialogs dialogs, PanelGate gate, IPreviewDisplays displays,
        Func<PreviewDisplay?> currentScreen, Func<IDisposable> suppressCaptureControls, Action showControls, Action<bool> setDialogMode )
    {
        ArgumentNullException.ThrowIfNull( owner );
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( dialogs );
        ArgumentNullException.ThrowIfNull( gate );
        ArgumentNullException.ThrowIfNull( displays );
        ArgumentNullException.ThrowIfNull( currentScreen );
        ArgumentNullException.ThrowIfNull( suppressCaptureControls );
        ArgumentNullException.ThrowIfNull( showControls );
        ArgumentNullException.ThrowIfNull( setDialogMode );

        _owner = owner;
        _session = session;
        _dialogs = dialogs;
        _gate = gate;
        _displays = displays;
        _currentScreen = currentScreen;
        _suppressCaptureControls = suppressCaptureControls;
        _showControls = showControls;
        _setDialogMode = setDialogMode;
    }

    internal async Task<string?> ChooseImageFileAsync( CancellationToken stop )
    {
        if ( _gate.Busy || _gate.Quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        if ( _dialogs is not IPreviewImagePicker picker )
        {
            throw new InvalidOperationException( "The image chooser is unavailable." );
        }

        _gate.BeginBusy( );
        try
        {
            _showControls( );
            _setDialogMode( true );
            var path = await picker.OpenImageAsync( _owner );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            _setDialogMode( false );
            _gate.EndBusy( );
        }
    }

    internal async Task<string?> ChoosePdfFileAsync( CancellationToken stop )
    {
        if ( _gate.Busy || _gate.Quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        if ( _dialogs is not IPreviewPdfPicker picker )
        {
            throw new InvalidOperationException( "The PDF chooser is unavailable." );
        }

        _gate.BeginBusy( );
        try
        {
            _showControls( );
            _setDialogMode( true );
            var path = await picker.OpenPdfAsync( _owner );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            if ( !_gate.Quitting )
            {
                _setDialogMode( false );
            }

            _gate.EndBusy( );
        }
    }

    internal async Task<string?> ChooseVectorFileAsync( PreviewVectorDestination destination, CancellationToken stop )
    {
        if ( _gate.Busy || _gate.Quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        _gate.BeginBusy( );
        try
        {
            _showControls( );
            _setDialogMode( true );
            var configured = _session.Controller.State.Config.Capture.ScreenshotDirectory;
            var directory = PreviewExportService.ResolveDirectory( configured, PreviewExportService.UserHome( ) );
            var suggested = Path.Combine( directory, destination.SuggestedName );
            var path = await _dialogs.SaveFileAsync( _owner, destination.Title, destination.Extension, suggested );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            if ( !_gate.Quitting )
            {
                _setDialogMode( false );
            }

            _gate.EndBusy( );
        }
    }

    internal async Task<PreviewCaptureTarget?> ChooseRecordingDisplayAsync( uint? remembered, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var displays = _displays.Read( );
        var display = displays.FirstOrDefault( item => ( uint ) item.Id == remembered );
        if ( display is null )
        {
            if ( _gate.Busy || _gate.Quitting || _dialogs is not IPreviewRecordingPicker picker )
            {
                throw new InvalidOperationException( "The recording display chooser is unavailable while a file action is open." );
            }

            _gate.BeginBusy( );
            try
            {
                _showControls( );
                _setDialogMode( true );
                display = await picker.ChooseRecordingDisplayAsync( _owner, displays, _currentScreen( ), stop );
            }
            finally
            {
                if ( !_gate.Quitting )
                {
                    _setDialogMode( false );
                }

                _gate.EndBusy( );
            }
        }

        stop.ThrowIfCancellationRequested( );
        if ( display is null )
        {
            return null;
        }

        var current = _displays
            .Read( )
            .FirstOrDefault( item => item.Id == display.Id );
        if ( current is null || !display.HasSameGeometry( current ) )
        {
            throw new IOException( "The recording display changed during selection." );
        }

        var target = PreviewCaptureTarget.ForRecording( display, _suppressCaptureControls );
        _owner.Hide( );

        return target;
    }
}
