using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>What the monitors other than the toolbar's paint of the frame the toolbar's monitor paints.</summary>
public sealed partial class MonitorPolicy<THost>
{
    /// <summary>
    /// What another monitor shows: the board over its whole surface, everything placed on the canvas, the pointer's presentation where it
    /// falls on this monitor, and its quiet status line, <paramref name="quiet"/>. Chrome is placed on the toolbar's monitor, so it stays there.
    /// </summary>
    public ImmutableArray<DisplayNode> NodesElsewhere( THost host, ImmutableArray<DisplayNode> nodes, Size2 size, DisplayNode? quiet )
    {
        var place = PlaceOf( host );
        var shown = ImmutableArray.CreateBuilder<DisplayNode>( nodes.Length );
        foreach ( var node in nodes )
        {
            if ( node.Key.Layer == NodeLayer.Background )
            {
                shown.Add( node with { Bounds = new( 0, 0, size.Width, size.Height ) } );
            }
            else if ( node.Space == NodeSpace.World )
            {
                shown.Add( node );
            }
            else if ( IsPointerPresentation( node ) )
            {
                shown.Add( Presented( node, place, size ) );
            }
        }

        if ( quiet is not null )
        {
            shown.Add( quiet );
        }

        return shown.ToImmutable( );
    }

    /// <summary>
    /// The laser, its ink, click highlights and the spotlight, which the toolbar's monitor places in its own coordinates and which follow
    /// the pointer onto every monitor showing the active page.
    /// </summary>
    private static bool IsPointerPresentation( DisplayNode node ) =>
        node is { Key.Layer: NodeLayer.Presentation, Space: NodeSpace.Screen, Payload: PresentationVisual };

    /// <summary>
    /// A presentation node moved by this monitor's place relative to the toolbar's, so each monitor draws the part that falls on it. The
    /// spotlight dims this whole monitor around the same opening; a magnified opening magnifies on the toolbar's monitor only, which has the
    /// pixels to read.
    /// </summary>
    private static DisplayNode Presented( DisplayNode node, Vector2 place, Size2 size )
    {
        var moved = node with { Offset = node.Offset + place * -1 };
        if ( node.Payload is not PresentationVisual { Kind: PresentationKind.Spotlight } spotlight )
        {
            return moved;
        }

        var surface = new Rect2( place.X, place.Y, place.X + size.Width, place.Y + size.Height );

        return moved with { Bounds = surface, Payload = spotlight.WithoutMagnification( ) };
    }
}
