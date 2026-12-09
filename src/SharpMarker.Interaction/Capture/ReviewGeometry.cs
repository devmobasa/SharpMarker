using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

[Flags]
public enum CropHandle
{
    None = 0, Move = 1, NewRectangle = 2, Left = 4, Top = 8, Right = 16, Bottom = 32
}

public readonly record struct PixelCrop( int Left, int Top, int Right, int Bottom )
{
    // Logical coordinates may have a little noise around a native pixel edge.
    private const double RasterEdgeTolerance = 1e-3;

    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public Rect2 Bounds => new( Left, Top, Right, Bottom );

    /// <summary>Maps a screen question's region into the frozen raster it will save.</summary>
    public static PixelCrop? InViewport( Size2 viewport, int width, int height, Rect2? region, Affine2 toPixels )
    {
        if ( region is null )
        {
            return new( 0, 0, width, height );
        }

        var logical = new Rect2( 0, 0, viewport.Width, viewport.Height );
        var raster = new Rect2( 0, 0, width, height );
        var pixels = logical.Encloses( region.Value ) ? toPixels.Transform( region.Value ).Intersect( raster ) : null;
        var output = new CaptureGeometry( null, 0, 0, width, height, width, height );

        return pixels is { } mapped ? FromOutputRegion( output, mapped, width, height ) : null;
    }

    /// <summary>Maps a global logical region wholly inside an output to outward-rounded edges of its captured raster.</summary>
    public static PixelCrop? FromOutputRegion( CaptureGeometry output, Rect2 region, int rasterWidth, int rasterHeight )
    {
        if ( output is { LogicalWidth: <= 0 } or { LogicalHeight: <= 0 } || rasterWidth <= 0 || rasterHeight <= 0 ||
             region.Left < output.X || region.Top < output.Y ||
             region.Right > ( double ) output.X + output.LogicalWidth || region.Bottom > ( double ) output.Y + output.LogicalHeight )
        {
            return null;
        }

        var sx = ( double ) rasterWidth / output.LogicalWidth;
        var sy = ( double ) rasterHeight / output.LogicalHeight;
        var left = ( int ) Math.Floor( (( double ) region.Left - output.X) * sx + RasterEdgeTolerance );
        var top = ( int ) Math.Floor( (( double ) region.Top - output.Y) * sy + RasterEdgeTolerance );
        var right = Math.Min( rasterWidth, ( int ) Math.Ceiling( (( double ) region.Right - output.X) * sx - RasterEdgeTolerance ) );
        var bottom = Math.Min( rasterHeight, ( int ) Math.Ceiling( (( double ) region.Bottom - output.Y) * sy - RasterEdgeTolerance ) );

        return right > left && bottom > top ? new( left, top, right, bottom ) : null;
    }
}

public static class ReviewGeometry
{
    public static Rect2 Fit( Size2 viewport, int width, int height )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan( width, 1 );
        ArgumentOutOfRangeException.ThrowIfLessThan( height, 1 );
        var scale = MathF.Max( 0, MathF.Min( 1, MathF.Min( viewport.Width * .9f / width, viewport.Height * .8f / height ) ) );
        var w = width * scale;
        var h = height * scale;
        var left = (viewport.Width - w) / 2;
        var top = (viewport.Height - h) / 2;

        return new( left, top, left + w, top + h );
    }

    public static PixelCrop Drag( PixelCrop crop, PixelCrop image, CropHandle handle, Point2 start, Point2 point )
    {
        var dx = ( int ) MathF.Round( point.X - start.X, MidpointRounding.AwayFromZero );
        var dy = ( int ) MathF.Round( point.Y - start.Y, MidpointRounding.AwayFromZero );
        if ( handle == CropHandle.NewRectangle )
        {
            var left = Math.Clamp( ( int ) MathF.Round( MathF.Min( start.X, point.X ) ), 0, image.Right - 1 );
            var top = Math.Clamp( ( int ) MathF.Round( MathF.Min( start.Y, point.Y ) ), 0, image.Bottom - 1 );
            var right = Math.Clamp( ( int ) MathF.Round( MathF.Max( start.X, point.X ) ), left + 1, image.Right );
            var bottom = Math.Clamp( ( int ) MathF.Round( MathF.Max( start.Y, point.Y ) ), top + 1, image.Bottom );

            return new( left, top, right, bottom );
        }

        if ( handle == CropHandle.Move )
        {
            dx = Math.Clamp( dx, -crop.Left, image.Right - crop.Right );
            dy = Math.Clamp( dy, -crop.Top, image.Bottom - crop.Bottom );

            return new( crop.Left + dx, crop.Top + dy, crop.Right + dx, crop.Bottom + dy );
        }

        return new( handle.HasFlag( CropHandle.Left ) ? Math.Clamp( crop.Left + dx, 0, crop.Right - 1 ) : crop.Left,
            handle.HasFlag( CropHandle.Top ) ? Math.Clamp( crop.Top + dy, 0, crop.Bottom - 1 ) : crop.Top,
            handle.HasFlag( CropHandle.Right ) ? Math.Clamp( crop.Right + dx, crop.Left + 1, image.Right ) : crop.Right,
            handle.HasFlag( CropHandle.Bottom ) ? Math.Clamp( crop.Bottom + dy, crop.Top + 1, image.Bottom ) : crop.Bottom );
    }

    public static Point2 ImagePoint( Rect2 fit, int width, Point2 screen )
    {
        var scale = fit.Width / width;

        return scale <= 0
            ? default
            : new( Math.Clamp( (screen.X - fit.Left) / scale, 0, width ), Math.Clamp( (screen.Y - fit.Top) / scale, 0, fit.Height / scale ) );
    }

    public static Rect2 ScreenCrop( Rect2 fit, int width, PixelCrop crop )
    {
        var scale = fit.Width / width;

        return new( fit.Left + crop.Left * scale, fit.Top + crop.Top * scale, fit.Left + crop.Right * scale, fit.Top + crop.Bottom * scale );
    }

    /// <summary>
    /// Where <paramref name="crop"/> of an image <paramref name="width"/> × <paramref name="height"/> pixels large lies on the page, the
    /// image filling <paramref name="region"/> there.
    /// </summary>
    public static Rect2 PageCrop( Rect2 region, int width, int height, PixelCrop crop )
    {
        var sx = region.Width / width;
        var sy = region.Height / height;

        return new( region.Left + crop.Left * sx, region.Top + crop.Top * sy, region.Left + crop.Right * sx, region.Top + crop.Bottom * sy );
    }

    public static CropHandle Hit( Rect2 crop, Point2 point )
    {
        var left = MathF.Abs( point.X - crop.Left ) <= 6;
        var right = MathF.Abs( point.X - crop.Right ) <= 6;
        var top = MathF.Abs( point.Y - crop.Top ) <= 6;
        var bottom = MathF.Abs( point.Y - crop.Bottom ) <= 6;
        var middleX = MathF.Abs( point.X - crop.Center.X ) <= 6;
        var middleY = MathF.Abs( point.Y - crop.Center.Y ) <= 6;
        var horizontal = left ? CropHandle.Left : right ? CropHandle.Right : CropHandle.None;
        var vertical = top ? CropHandle.Top : bottom ? CropHandle.Bottom : CropHandle.None;
        if ( (left || right) && (top || bottom || middleY) || (top || bottom) && middleX )
        {
            return horizontal | vertical;
        }

        return crop.Contains( point ) ? CropHandle.Move : CropHandle.NewRectangle;
    }
}
