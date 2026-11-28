namespace SharpMarker.Domain.Kinds;

/// <summary>Crop coordinates are upright image pixels; surviving pixels retain their world positions.</summary>
public static class ImageGeometry
{
    public static ImageShape Crop( ImageShape image, Rect2? crop, AssetInfo metadata )
    {
        var whole = new Rect2( 0, 0, metadata.Width, metadata.Height );
        var before = image.Crop ?? whole;
        var next = crop ?? whole;
        if ( image.Asset != metadata.Id ||
             next.Width < 1 ||
             next.Height < 1 ||
             next.Left < 0 ||
             next.Top < 0 ||
             next.Right > whole.Right ||
             next.Bottom > whole.Bottom ||
             !Coordinate.Editable( next ) ||
             next.Left != MathF.Truncate( next.Left ) ||
             next.Top != MathF.Truncate( next.Top ) ||
             next.Right != MathF.Truncate( next.Right ) ||
             next.Bottom != MathF.Truncate( next.Bottom ) )
        {
            return image;
        }

        var sx = image.Size.Width / before.Width;
        var sy = image.Size.Height / before.Height;
        var size = new Size2( next.Width * sx, next.Height * sy );
        var changed = image with { Crop = crop, Size = size };
        var oldBounds = new Rect2( 0, 0, image.Size.Width, image.Size.Height );
        var newBounds = new Rect2( 0, 0, size.Width, size.Height );
        var fixedPoint = new Point2( (next.Left - before.Left) * sx, (next.Top - before.Top) * sy );

        return ( ImageShape ) ShapeTransforms.ApplyLocalChange( image, changed, oldBounds, newBounds, fixedPoint, default );
    }
}
