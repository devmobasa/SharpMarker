using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

public sealed record ScrollVisual( int Offset, int Visible, int Total, int LastOffset );

internal static class ScrollIndicator
{
    internal static void Build( DisplayListBuilder builder, string owner, Rect2 bounds, int offset, int visible, int total, int? lastOffset = null,
        NodeLayer layer = NodeLayer.Overlay )
    {
        var last = lastOffset ?? Math.Max( 0, total - visible );
        if ( last == 0 || bounds.Height <= 0 )
        {
            return;
        }

        builder.Add( new( new( layer, owner + LocalNames.Scroll, 0 ), new( bounds.Right - 5, bounds.Top, bounds.Right - 1, bounds.Bottom ), NodeSpace.Screen,
            new ScrollVisual( offset, visible, total, last ) ) );
    }
}

file static class LocalNames
{
    internal const string Scroll = ":scroll";
}
