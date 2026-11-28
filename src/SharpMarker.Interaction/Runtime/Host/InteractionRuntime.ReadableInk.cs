using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Readable ink: the toolbar's warning dot and the colour picker's hint judge the colour against the board shown.</summary>
internal sealed partial class InteractionRuntime
{
    /// <summary>The board the page shows, with its colour; none on the live desktop, a frozen desktop or a picture page.</summary>
    internal Rgba? InkBoard => State.ShownBackdrop.Board;

    /// <summary>
    /// The board's name when ink of this colour, set from the toolbar for the selection, the text being typed or the next drawing, is hard
    /// to see on the page's board; null where it reads, or where the page has no board.
    /// </summary>
    internal string? HardToSeeOn( Rgba ink )
    {
        var tools = State.PreviewTools ?? State.Session.Tools;
        var target = TypedShape ?? PrimaryOfSelection( );
        if ( !ReadableInk.IsHardToSee( ink, InkBoard, target, tools, State.StrokeHalo ) )
        {
            return null;
        }

        return UiLabels.BoardName( State.Session.Document, State.Scene, UiText.Labels );
    }

    private Shape? PrimaryOfSelection( ) => State.Selection.IsEmpty ? null : State.PrimaryShape;
}
