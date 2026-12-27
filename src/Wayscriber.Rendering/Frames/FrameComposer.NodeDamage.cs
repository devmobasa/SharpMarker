using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Presentation;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering;

/// <summary>
/// How each kind of payload is damaged, in one table: how far it paints, whether it paints exactly under any clip, so that damage crossing it
/// is repainted where it crosses and not over the whole node, the damage its own change makes where that is less than its whole bounds before
/// and after, and whether a change keeps the text it lays out. A visual with rules of its own adds them here.
/// </summary>
public sealed partial class FrameComposer
{
    private abstract class NodeDamage
    {
        /// <summary>Where the node paints in its own space, with room for its smoothed edges.</summary>
        internal virtual Rect2 PaintedBounds( DisplayNode node ) => node.Bounds.Inflate( 2 );

        /// <summary>Whether the node paints the same pixels under any clip, so that damage crossing it need not spread to the whole node.</summary>
        internal virtual bool PaintsExactlyUnderClip( DisplayNode node, float scale ) => false;

        /// <summary>
        /// Damages what changed as <paramref name="old"/> became <paramref name="node"/>, either of them none as the node appears or goes, where
        /// that is less than both whole bounds. Answers false where it is not, and both whole bounds are damaged.
        /// </summary>
        internal virtual bool DamageChange( DisplayNode? old, DisplayNode? node, Viewport viewport, float scale, DamageRegions damage ) => false;

        /// <summary>Whether a payload that changed from <paramref name="before"/> into <paramref name="after"/> still lays out the same text.</summary>
        internal virtual bool KeepsText( object? before, object after ) => false;
    }

    /// <summary>Chrome repainted whole wherever it changes or damage crosses it.</summary>
    private sealed class ChromeNode : NodeDamage;

    /// <summary>A widget, which keeps its text across a change that leaves its kind, labels, slider and help font as they were.</summary>
    private sealed class WidgetNode : NodeDamage
    {
        internal override bool KeepsText( object? before, object after ) => SameChromeText( before, after );
    }

    /// <summary>A spotlight drawn from its cached mask paints exactly under any clip, and its motion damages only its holes.</summary>
    private sealed class PresentationNode : NodeDamage
    {
        internal override bool PaintsExactlyUnderClip( DisplayNode node, float scale ) => IsCachedSpotlight( node, scale );

        internal override bool DamageChange( DisplayNode? old, DisplayNode? node, Viewport viewport, float scale, DamageRegions damage ) =>
            node is not null && SpotlightMotionDamage( old, node, scale, damage );
    }

    /// <summary>The region picker's scrim, which damages only what changed in it.</summary>
    private sealed class RegionNode : NodeDamage
    {
        internal override bool PaintsExactlyUnderClip( DisplayNode node, float scale ) => true;

        internal override bool DamageChange( DisplayNode? old, DisplayNode? node, Viewport viewport, float scale, DamageRegions damage ) =>
            node is not null && RegionMotionDamage( old, node, scale, damage );
    }

    /// <summary>An outline whose appearance, change and removal damage only its edges when it paints the same under any clip.</summary>
    private sealed class OutlineNode(
        Func<DisplayNode?, DisplayNode?, float, DamageRegions, bool> damageChange,
        Func<DisplayNode, bool>? paintsExactly = null ) : NodeDamage
    {
        internal override bool PaintsExactlyUnderClip( DisplayNode node, float scale ) => paintsExactly?.Invoke( node ) ?? true;

        internal override bool DamageChange( DisplayNode? old, DisplayNode? node, Viewport viewport, float scale, DamageRegions damage ) =>
            damageChange( old, node, scale, damage );
    }

    /// <summary>A live shape, or a recognised shape's preview, which paints as far as its painted bounds reach.</summary>
    private sealed class ShapeNode( ShapePainter shapes ) : NodeDamage
    {
        internal override Rect2 PaintedBounds( DisplayNode node ) => node.Payload switch
        {
            RecognizedShapeVisual recognized => shapes.PaintedBounds( recognized.Shape ),
            _ => shapes.PaintedBounds( ( Shape ) node.Payload )
        };
    }

    /// <summary>
    /// The ink being drawn: it paints as far as its node and its halo reach, exactly under any clip, and points appended to it damage only its
    /// newest segments.
    /// </summary>
    private sealed class InkNode( ShapePainter shapes ) : NodeDamage
    {
        internal override Rect2 PaintedBounds( DisplayNode node ) => node.Bounds.Inflate( 2 + InkHaloExtent( (( InkVisual ) node.Payload).Prototype ) );

        internal override bool PaintsExactlyUnderClip( DisplayNode node, float scale ) => true;

        internal override bool DamageChange( DisplayNode? old, DisplayNode? node, Viewport viewport, float scale, DamageRegions damage )
        {
            if ( old?.Payload is not InkVisual before || node?.Payload is not InkVisual after || !InkDamage.CanAppend( before, after ) )
            {
                return false;
            }

            var bounds = InkDamage.Bounds( before, after, shapes.HaloPadding( after.Prototype ) );
            damage.Add( ShapePainter.DeviceRect( viewport.ToScreen( bounds ), scale ) );

            return true;
        }

        private static float InkPadding( Style style )
        {
            var cap = style.Cap == LineCap.Square ? style.Width * 0.7072f : style.Width / 2;

            return style.Join == LineJoin.Miter ? Math.Max( cap, style.Width * 4 ) : cap;
        }

        /// <summary>
        /// How far a halo under live ink reaches beyond the ink's own half width, which its node already takes in: the ink widened by the rim,
        /// so square caps and mitres reach as far as the rim does; nothing while no halo shows.
        /// </summary>
        private float InkHaloExtent( StrokeShape prototype )
        {
            var halo = shapes.HaloPadding( prototype );
            if ( halo == 0 )
            {
                return 0;
            }

            var style = prototype.Style;

            return InkPadding( style with { Width = style.Width + 2 * halo } ) - style.Width / 2;
        }
    }

    private static readonly NodeDamage Chrome = new ChromeNode( );

    private static readonly NodeDamage Widget = new WidgetNode( );

    private static readonly NodeDamage Presentation = new PresentationNode( );

    private static readonly NodeDamage Region = new RegionNode( );

    private static readonly NodeDamage CopyFlash = new OutlineNode( CopyFlashDamage );

    private static readonly NodeDamage SelectionFrame = new OutlineNode( SelectionFrameDamage.Apply, SelectionFrameDamage.IsAxisAligned );

    /// <summary>The damage rules of a payload's kind.</summary>
    private NodeDamage DamageFor( object payload ) => payload switch
    {
        InkVisual => _inkDamage,
        Shape or RecognizedShapeVisual => _shapeDamage,
        WidgetVisual => Widget,
        PresentationVisual => Presentation,
        ScreenRegionVisual => Region,
        CopyFlashVisual => CopyFlash,
        SelectionFrameVisual => SelectionFrame,
        _ => Chrome
    };
}
