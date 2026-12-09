using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The question's badge layout in native crop pixels and its transform to the interactive surface.</summary>
public sealed record QuestionMarksVisual( Scene Scene, ImmutableDictionary<AssetId, AssetInfo> Assets, ImmutableArray<ShapeId> DrawingOrder,
    Viewport View, Rect2? Region, List<VisibleCaptureMark> Marks, List<CaptureBadge> Badges, Affine2 ToScreen )
{
    public static QuestionMarksVisual? Create( Scene scene, ImmutableDictionary<AssetId, AssetInfo> assets, ImmutableArray<ShapeId> order,
        Viewport view, Rect2? region, ShapeKindRegistry kinds, ShapeContext context )
    {
        var native = view.Frozen?.PixelSize ?? view.Size;
        var toPixels = Affine2.Scale( native.Width / view.Size.Width, native.Height / view.Size.Height );
        var crop = PixelCrop.InViewport( view.Size, ( int ) native.Width, ( int ) native.Height, region, toPixels );
        if ( crop is not { } pixels )
        {
            return null;
        }

        var marks = CaptureMarkGeometry.Read( scene.Shapes, order, kinds, context, view.Reset( ), toPixels, pixels.Bounds );
        var sources = marks.Select( static mark => new CaptureBadgeSource( mark.Number, mark.Pixels, mark.Anchor, mark.Shape.Style.Stroke ) );
        var badges = CaptureBadgeLayout.Place( sources, new( pixels.Width, pixels.Height ), toPixels.M22 );
        var toScreen = ToScreenTransform( pixels, toPixels );

        return new( scene, assets, order, view, region, marks, badges, toScreen );
    }

    private static Affine2 ToScreenTransform( PixelCrop crop, Affine2 toPixels ) => Affine2
        .Translation( new( crop.Left, crop.Top ) )
        .Then( Affine2.Scale( 1 / toPixels.M11, 1 / toPixels.M22 ) );

    internal Rect2? BadgeBounds( ShapeId id )
    {
        foreach ( var badge in Badges )
        {
            if ( Marks[badge.Number - 1].Shape.Id == id )
            {
                return ToScreen.Transform( badge.Bounds );
            }
        }

        return null;
    }
}
