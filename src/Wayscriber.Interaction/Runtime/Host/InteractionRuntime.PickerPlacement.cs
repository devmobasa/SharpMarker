using Wayscriber.Domain;
using Wayscriber.Interaction.Commands;

namespace Wayscriber.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    /// <summary>Freeze the target before opening a modal picker; reading the router afterwards would find the picker's own text field.</summary>
    internal Rect2? PickerAnchor( Rect2? opener = null )
    {
        if ( Text.Active?.TextInput is { } input )
        {
            return input.CursorRect;
        }

        var bounds = State.Kinds.SelectionBounds( SelectionLookup.Shapes( State.Index, State.Selection ), State.ShapeContext );

        return bounds is { } selection ? State.Viewport.ToScreen( selection ) : opener;
    }

    internal Rect2? PickerCandidates => Text.Active?.TextInput?.CandidateRect;

    internal Rect2? PickerLine => Text.Active?.PickerLine;
}
