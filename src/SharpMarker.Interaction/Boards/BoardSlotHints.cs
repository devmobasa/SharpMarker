using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

/// <summary>Number chips for the same first nine listed boards that Ctrl+Shift+1–9 opens.</summary>
internal static class BoardSlotHints
{
    internal const float Width = 24;

    internal const float MenuWidth = 32;

    internal const float EdgeInset = 4;

    internal const float MenuInset = 34;

    private const int MaximumSlot = 9;

    internal static void Add( DisplayListBuilder builder, Document document, BoardId board, Rect2 bounds, NodeLayer layer, string owner )
    {
        var index = 0;
        foreach ( var listed in document.ListedBoards( ) )
        {
            index++;
            if ( index > MaximumSlot )
            {
                return;
            }

            if ( listed.Id == board )
            {
                var label = index.ToString( CultureInfo.InvariantCulture );
                builder.Add( new( new( layer, owner, index ), bounds, NodeSpace.Screen, new ChipVisual( label, 1 ) { FontSize = 11 } ) );

                return;
            }
        }
    }

    internal const string Panel = "hold-board-slot:panel";

    internal const string Peek = "hold-board-slot:peek";

    internal const string Badge = "hold-board-slot:badge";
}
