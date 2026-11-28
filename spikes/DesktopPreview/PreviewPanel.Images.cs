using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewImagePicker
{
    Task<string?> OpenImageAsync( Avalonia.Controls.Window owner );
}

internal sealed partial class PreviewPanel
{
    private Func<CancellationToken, OperationCompletion> PrepareImageReload( LoadImage request )
    {
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );

        // Recovery's safe save destination is independent of the named source whose missing image the user retries.
        return SessionFiles.PrepareImageReload( request, _session.Snapshot, policy, _drawingPath );
    }

    private async Task<string?> ChooseImageFileAsync( CancellationToken stop )
    {
        if ( _busy || _quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        if ( _dialogs is not IPreviewImagePicker picker )
        {
            throw new InvalidOperationException( "The image chooser is unavailable." );
        }

        BeginBusy( );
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
            EndBusy( );
        }
    }
}
