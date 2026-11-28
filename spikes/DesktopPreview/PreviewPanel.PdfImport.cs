namespace SharpMarker.DesktopPreview;

internal interface IPreviewPdfPicker
{
    Task<string?> OpenPdfAsync( Avalonia.Controls.Window owner );
}

internal sealed partial class PreviewPanel
{
    private async Task<string?> ChoosePdfFileAsync( CancellationToken stop )
    {
        if ( _busy || _quitting )
        {
            throw new InvalidOperationException( "Finish the current file action first." );
        }

        if ( _dialogs is not IPreviewPdfPicker picker )
        {
            throw new InvalidOperationException( "The PDF chooser is unavailable." );
        }

        BeginBusy( );
        try
        {
            ShowControls( );
            SetDialogMode( true );
            var path = await picker.OpenPdfAsync( this );
            stop.ThrowIfCancellationRequested( );

            return path;
        }
        finally
        {
            if ( !_quitting )
            {
                SetDialogMode( false );
            }

            EndBusy( );
        }
    }
}
