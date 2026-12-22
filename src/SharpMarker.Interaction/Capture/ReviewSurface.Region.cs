using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Capture;

internal sealed partial class ReviewSurface
{

    private System.Collections.Immutable.ImmutableArray<string> ButtonIds =>
        image.Region is null ? ReviewNodeNames.Export : ReviewNodeNames.Region;

    private System.Collections.Immutable.ImmutableArray<string> ButtonNames =>
        image.Region is null ? app.UiText.Capture.ExportButtons : app.UiText.Capture.RegionButtons;

    private Outcome? RegionKey( KeyEvent key )
    {
        if ( key is { Repeat: true, Key: KeyCode.Enter or KeyCode.B or KeyCode.D or KeyCode.X or KeyCode.R or KeyCode.Z or KeyCode.Y } )
        {
            return Outcome.Consumed;
        }

        if ( CutKey( key ) is { } edit )
        {
            return edit;
        }

        if ( key.Key == KeyCode.Enter )
        {
            return Deliver( false, "both" );
        }

        if ( key is { Mods: Modifiers.None, Key: KeyCode.B } )
        {
            return Board( );
        }

        if ( key is { Mods: Modifiers.None, Key: KeyCode.D } )
        {
            return ToggleDrawings( );
        }

        return null;
    }

    private Outcome RegionButton( int index )
    {
        switch ( index )
        {
            case 0:
                return Deliver( true, "clipboard" );
            case 1:
                return Deliver( false, "file" );
            case 2:
                return Deliver( false, "both" );
            case 3:
                return Board( );
            case 4:
                app.Close( );

                return app.CancelCuts( );
            case RegionControls.Cut:
                ToggleCut( );

                return Outcome.Consumed;
            case RegionControls.Undo:
                return UndoCut( );
            case RegionControls.Redo:
                return RedoCut( );
            case RegionControls.Reset:
                return ResetCuts( );
            case RegionControls.Drawings:
                return ToggleDrawings( );
        }

        return Outcome.Consumed;
    }

    private Outcome ToggleDrawings( )
    {
        if ( image.Region?.Drawings is null )
        {
            _message = image.Region?.DrawingsFailure?.Format( app.UiText ) ?? app.UiText.Capture.DrawingsUnavailable;

            return Outcome.Consumed;
        }

        _includeDrawings = !_includeDrawings;

        return RefreshCuts( );
    }

    /// <summary>Where the crop was on the page, before any cuts collapse it: what a delivery that reaches the clipboard flashes.</summary>
    private CopyFlashTarget CropFlash( RegionReviewImage region ) =>
        CopyFlashTarget.Over( region.Scene, ReviewGeometry.PageCrop( region.Bounds, image.Width, image.Height, _crop ) );

    private Outcome Board( )
    {
        if ( !CutPreviewReady )
        {
            return Outcome.Consumed;
        }

        if ( app.FileActionRefusal is { } refusal )
        {
            Tell( $"{app.UiText.Capture.CloseReviewFirst} · {refusal}" );

            return Outcome.Consumed;
        }

        var admitted = app.Board( OutputImage, image.Region!, OutputCrop, CutBoardBounds );
        _delivery = admitted.Id;
        if ( _delivery is not null )
        {
            _start = null;
            _cutStart = null;
            Instruct( static text => text.AddingImageEscapeRequestsCancellation );
        }

        return admitted.Outcome;
    }

    internal void Imported( OperationId operation, bool inserted, string? text )
    {
        if ( _delivery != operation )
        {
            return;
        }

        _delivery = null;
        _message = text ?? app.UiText.Capture.ImageNotAdded;
        if ( inserted )
        {
            app.Close( );
        }
    }

    private bool RegionButtonEnabled( int index ) => index switch
    {
        < RegionControls.Cancel => CutPreviewReady,
        RegionControls.Undo => !_cuts.IsEmpty,
        RegionControls.Redo => !_redoCuts.IsEmpty,
        RegionControls.Drawings => image.Region?.Drawings is not null,
        _ => true
    };

    /// <summary>Whether a button that turns something on and off is on; null for one that acts.</summary>
    private bool? RegionToggle( int index ) => index switch
    {
        RegionControls.Cut => _cutArmed,
        RegionControls.Drawings => _includeDrawings,
        _ => null
    };

    private static class RegionControls
    {
        internal const int Both = 2;

        internal const int Cancel = 4;

        internal const int SecondRow = 5;

        internal const int Cut = 5;

        internal const int Undo = 6;

        internal const int Redo = 7;

        internal const int Reset = 8;

        internal const int Drawings = 9;
    }
}

file static class ReviewNodeNames
{
    internal static readonly System.Collections.Immutable.ImmutableArray<string> Export = ["reset", "copy", "save", "close"];

    internal static readonly System.Collections.Immutable.ImmutableArray<string> Region =
        ["copy", "save", "both", "board", "cancel", "cut", "undo", "redo", "reset", "include drawings"];
}
