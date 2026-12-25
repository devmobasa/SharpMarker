using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal interface IPreviewImagePicker
{
    Task<string?> OpenImageAsync( Avalonia.Controls.Window owner );
}

internal sealed partial class PreviewPanel
{
    private Func<CancellationToken, OperationCompletion> PrepareImageReload( LoadImage request )
    {
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );

        // Retry missing images at the drawing's source even before the first explicit save after recovery.
        return SessionFiles.PrepareImageReload( request, _session.Snapshot, policy, _drawingPath );
    }

    private async Task<string?> ChooseImageFileAsync( CancellationToken stop )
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
            ShowControls( );
            SetDialogMode( true );
            var path = await picker.OpenImageAsync( this );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            SetDialogMode( false );
            _gate.EndBusy( );
        }
    }
}
