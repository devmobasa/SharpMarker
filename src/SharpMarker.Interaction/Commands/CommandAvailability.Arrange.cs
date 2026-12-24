using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal static partial class CommandAvailability
{
    /// <summary>Aligning takes two items and distributing three, a group being one.</summary>
    private static Availability? ArrangeRefusal( string name, Shape[] selected, CommandContext context )
    {
        var items = SceneEdits.ArrangeItemCount( selected );
        if ( name is CommandNames.DistributeHorizontally or CommandNames.DistributeVertically )
        {
            if ( items >= SceneEdits.MinimumDistributeItems )
            {
                return null;
            }

            return new( RefusalReason.NeedTwoObjects, context.UiText.Refusals.SelectAtLeastThreeObjects );
        }

        if ( !IsAlign( name ) || items >= SceneEdits.MinimumAlignItems )
        {
            return null;
        }

        return new( RefusalReason.NeedTwoObjects, context.UiText.Refusals.SelectAtLeastTwoObjects );
    }

    private static bool IsAlign( string name ) => name is CommandNames.AlignLeft or CommandNames.AlignCenter or CommandNames.AlignRight or CommandNames.AlignTop
        or CommandNames.AlignMiddle or CommandNames.AlignBottom;
}
