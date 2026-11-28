using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal static partial class ToolbarIcons
{
    private const float HighlightCenterPixels = 12;

    private const float HighlightOuterRadiusPixels = 9;

    private const float HighlightInnerRadiusPixels = 4;

    public static bool Has( string key ) => Painters.ContainsKey( key );

    /// <summary>Draws the icon for <paramref name="key"/> centred on <paramref name="center"/>; returns false when there is none.</summary>
    public static bool Draw( SKCanvas canvas, string key, SKPoint center, float size, SKPaint ink )
    {
        if ( !Painters.TryGetValue( key, out var painter ) || !float.IsFinite( size ) || size <= 0 )
        {
            return false;
        }

        var style = ink.Style;
        var width = ink.StrokeWidth;
        var cap = ink.StrokeCap;
        var join = ink.StrokeJoin;
        using var geometry = new IconGeometry( );
        ink.Style = SKPaintStyle.Stroke;
        ink.StrokeWidth = 2;
        ink.StrokeCap = SKStrokeCap.Round;
        ink.StrokeJoin = SKStrokeJoin.Round;
        painter( geometry, ink );
        geometry.Draw( canvas, center, size * ToolbarIconStyle.InkPixels / ToolbarIconStyle.GridPixels, ink );
        ink.Style = style;
        ink.StrokeWidth = width;
        ink.StrokeCap = cap;
        ink.StrokeJoin = join;

        return true;
    }

    // Original privacy mask icon on the shared 24 px grid.
    private static void DrawRedaction( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( new SKRect( 3, 4, 21, 20 ), 2, 2, ink );
        ink.Style = SKPaintStyle.Fill;
        canvas.DrawRect( new SKRect( 6, 9, 18, 15 ), ink );
    }

    private static void Stroke( IconGeometry canvas, SKPaint ink, Action<SKPathBuilder> build, bool close = false )
    {
        using var builder = new SKPathBuilder( );
        build( builder );
        if ( close )
        {
            builder.Close( );
        }

        using var path = builder.Detach( );
        canvas.DrawPath( path, ink );
    }

    private static void Polyline( IconGeometry canvas, SKPaint ink, params float[] points ) => Stroke( canvas, ink, builder =>
    {
        builder.MoveTo( points[0], points[1] );
        for ( var index = 2; index + 1 < points.Length; index += 2 )
        {
            builder.LineTo( points[index], points[index + 1] );
        }
    } );

    private static void Dot( IconGeometry canvas, SKPaint ink, float x, float y, float radius )
    {
        ink.Style = SKPaintStyle.Fill;
        canvas.DrawCircle( x, y, radius, ink );
        ink.Style = SKPaintStyle.Stroke;
    }

    private static void DrawDrag( IconGeometry canvas, SKPaint ink )
    {
        foreach ( var y in new[] { 6f, 12f, 18f } )
        {
            Dot( canvas, ink, 9, y, 1.25f );
            Dot( canvas, ink, 15, y, 1.25f );
        }
    }

    private static void DrawSelect( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 5, 3.5f );
            path.LineTo( 17.8f, 12.2f );
            path.LineTo( 11.9f, 13.6f );
            path.LineTo( 9.2f, 19.2f );
        }, close: true );

        Polyline( canvas, ink, 12.1f, 13.6f, 17.1f, 18.6f );
    }

    private static void DrawPen( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 6.4f, 16.5f );
            path.LineTo( 15.7f, 7.2f );
            path.CubicTo( 16.55f, 6.35f, 17.95f, 6.35f, 18.8f, 7.2f );
            path.CubicTo( 19.65f, 8.05f, 19.65f, 9.45f, 18.8f, 10.3f );
            path.LineTo( 9.5f, 19.6f );
            path.LineTo( 5.4f, 20.5f );
        }, close: true );

        Polyline( canvas, ink, 14.7f, 8.3f, 17.7f, 11.3f );

        // A fine ink stroke tells the pen apart from the marker's broad swatch.
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 3.5f, 21 );
            path.CubicTo( 5.8f, 19.8f, 8.2f, 19.8f, 10.5f, 21 );
        } );
    }

    /// <summary>Wayscriber's Shape Pen: the pen with a small circle by its tip, ink that becomes a shape.</summary>
    private static void DrawShapePen( IconGeometry canvas, SKPaint ink )
    {
        DrawPen( canvas, ink );
        canvas.Save( );
        canvas.Translate( 11, 11 );
        canvas.Scale( 0.52f );
        canvas.DrawCircle( 12, 12, 8, ink );
        canvas.Restore( );
    }

    private static void DrawMarker( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 8, 3 );
            path.LineTo( 16, 3 );
            path.LineTo( 16, 12 );
            path.LineTo( 12, 17 );
            path.LineTo( 8, 12 );
        }, close: true );

        Polyline( canvas, ink, 8, 8, 16, 8 );
        Polyline( canvas, ink, 9.5f, 14.5f, 14.5f, 14.5f );
        ink.StrokeWidth = 3;
        Polyline( canvas, ink, 5, 21, 19, 21 );
        ink.StrokeWidth = 2;
    }

    private static void DrawCallout( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawCircle( 10.5f, 11.5f, 7, ink );

        // The leader tail keeps the badge from reading as a numbered list.
        Polyline( canvas, ink, 15.7f, 16.2f, 18.5f, 19,
            17.5f, 14.7f );

        Polyline( canvas, ink, 9.2f, 9.3f, 11, 8.2f,
            11, 15.3f );

        Polyline( canvas, ink, 9.4f, 15.3f, 12.6f, 15.3f );
    }

    private static void DrawStamp( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawCircle( 12, 6.5f, 3.2f, ink );
        Polyline( canvas, ink, 10.4f, 9.4f, 10.4f, 13, 5, 13, 5, 17, 19, 17, 19, 13, 13.6f, 13, 13.6f, 9.4f );
        Polyline( canvas, ink, 6, 20.5f, 18, 20.5f );
    }

    private static void DrawReplayPlay( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 8, 6 );
            path.LineTo( 18, 12 );
            path.LineTo( 8, 18 );
        }, close: true );
    }

    private static void DrawReplayPause( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 9, 6, 9, 18 );
        Polyline( canvas, ink, 15, 6, 15, 18 );
    }

    private static void DrawEraser( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 4.1f, 14.9f );
            path.LineTo( 12.5f, 6.5f );
            path.CubicTo( 13.28f, 5.72f, 14.52f, 5.72f, 15.3f, 6.5f );
            path.LineTo( 19.5f, 10.7f );
            path.CubicTo( 20.28f, 11.48f, 20.28f, 12.72f, 19.5f, 13.5f );
            path.LineTo( 13, 20 );
            path.LineTo( 8.9f, 20 );
        }, close: true );

        Polyline( canvas, ink, 7.5f, 11.5f, 14.4f, 18.4f );
        Polyline( canvas, ink, 13, 20, 20, 20 );
    }

    /// <summary>A pointer whose dotted beam ends in a bright spot with short rays, so it does not read as an eyedropper.</summary>
    private static void DrawLaser( IconGeometry canvas, SKPaint ink )
    {
        ink.StrokeWidth = 4;
        Polyline( canvas, ink, 3.5f, 20.5f, 8, 16 );
        ink.StrokeWidth = 1.6f;
        foreach ( var t in new[] { 0.15f, 0.45f, 0.75f } )
        {
            Dot( canvas, ink, 9.5f + 5.5f * t, 14.5f - 5.5f * t, 0.9f );
        }

        Dot( canvas, ink, 17.5f, 6.5f, 2.2f );

        // Five rays: the one toward the beam is left out so it does not merge with the beam's last dot.
        foreach ( var ray in new[] { 0, 1, 3, 4, 5 } )
        {
            var angle = ray * MathF.PI / 3;
            var (sin, cos) = MathF.SinCos( angle );
            Polyline( canvas, ink, 17.5f + 3.6f * cos, 6.5f + 3.6f * sin, 17.5f + 5.2f * cos, 6.5f + 5.2f * sin );
        }

        ink.StrokeWidth = 2;
    }

    private static void DrawLine( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 5, 18.5f, 19, 5.5f );
        Dot( canvas, ink, 5, 18.5f, 1.25f );
        Dot( canvas, ink, 19, 5.5f, 1.25f );
    }

    private static void DrawCurvedArrow( IconGeometry canvas, SKPaint ink )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( 4, 19 );
        builder.QuadTo( 4, 4, 20, 5 );
        builder.MoveTo( 15, 2 );
        builder.LineTo( 20, 5 );
        builder.LineTo( 16, 9 );
        using var path = builder.Detach( );
        canvas.DrawPath( path, ink );
    }

    private static void DrawPointyArrow( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawLine( 4, 20, 20, 4, ink );
        using var builder = new SKPathBuilder( );
        builder.MoveTo( 20, 4 );
        builder.LineTo( 10, 7 );
        builder.LineTo( 14, 10 );
        builder.LineTo( 17, 14 );
        builder.Close( );
        using var path = builder.Detach( );
        ink.Style = SKPaintStyle.Fill;
        canvas.DrawPath( path, ink );
        ink.Style = SKPaintStyle.Stroke;
    }

    private static void DrawArrow( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 5, 5.5f, 19, 18.5f );
        Polyline( canvas, ink, 13, 18.5f, 19, 18.5f,
            19, 12.5f );
    }

    private static void DrawRectangle( IconGeometry canvas, SKPaint ink ) => canvas.DrawRoundRect( 3, 4, 18, 16, 2, 2,
        ink );

    private static void DrawPolygon( IconGeometry canvas, SKPaint ink ) => Stroke( canvas, ink, builder =>
    {
        builder.MoveTo( 12, 3 );
        builder.LineTo( 21, 10 );
        builder.LineTo( 17, 21 );
        builder.LineTo( 7, 21 );
        builder.LineTo( 3, 10 );
    }, close: true );

    private static void DrawEllipse( IconGeometry canvas, SKPaint ink ) => canvas.DrawOval( 12, 12, 9, 8, ink );

    private static void DrawHighlightPointer( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawCircle( HighlightCenterPixels, HighlightCenterPixels, HighlightOuterRadiusPixels, ink );
        canvas.DrawCircle( HighlightCenterPixels, HighlightCenterPixels, HighlightInnerRadiusPixels, ink );
    }

    private static void DrawSpotlight( IconGeometry canvas, SKPaint ink )
    {
        // A dimmed frame with a bright opening.
        canvas.DrawRoundRect( 3, 4, 18, 16, 3, 3,
            ink );

        canvas.DrawCircle( 12, 12, 4.6f, ink );
        Dot( canvas, ink, 12, 12, 1.8f );
    }

    private static void DrawText( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 5, 5, 19, 5 );
        Polyline( canvas, ink, 12, 5, 12, 19 );
        Polyline( canvas, ink, 9, 19, 15, 19 );
    }

    /// <summary>A note card with a folded corner and two lines of writing.</summary>
    private static void DrawStickyNote( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 4, 4 );
            path.LineTo( 20, 4 );
            path.LineTo( 20, 14 );
            path.LineTo( 14, 20 );
            path.LineTo( 4, 20 );
        }, close: true );

        Polyline( canvas, ink, 14, 20, 14, 14,
            20, 14 );

        Polyline( canvas, ink, 8, 9, 16, 9 );
        Polyline( canvas, ink, 8, 13, 11, 13 );
    }

    private static void DrawShapes( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 4, 4, 7, 7, 1.5f, 1.5f,
            ink );

        canvas.DrawCircle( 8, 17, 3, ink );
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 15.5f, 11 );
            path.LineTo( 20, 19 );
            path.LineTo( 11, 19 );
        }, close: true );
    }

    private static void DrawUndo( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 8.5f, 5, 4.5f, 11,
            8.5f, 17 );

        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 4.5f, 11 );
            path.LineTo( 13, 11 );
            path.CubicTo( 16.31f, 11, 19, 15.69f, 19, 19 );
        } );
    }

    private static void DrawRedo( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 15.5f, 5, 19.5f, 11,
            15.5f, 17 );

        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 19.5f, 11 );
            path.LineTo( 11, 11 );
            path.CubicTo( 7.69f, 11, 5, 15.69f, 5, 19 );
        } );
    }

    private static void DrawScreenshot( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 4, 9, 4, 5,
            8, 5 );

        Polyline( canvas, ink, 16, 5, 20, 5,
            20, 9 );

        Polyline( canvas, ink, 20, 15, 20, 19,
            16, 19 );

        Polyline( canvas, ink, 8, 19, 4, 19,
            4, 15 );

        canvas.DrawCircle( 12, 12, 3.25f, ink );
    }

    private static void DrawOverflow( IconGeometry canvas, SKPaint ink )
    {
        foreach ( var x in new[] { 6f, 12f, 18f } )
        {
            Dot( canvas, ink, x, 12, 1.3f );
        }
    }

    private static void DrawRestore( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 5, 5, 5, 8,
            19, 8, 19, 5 );

        Polyline( canvas, ink, 8.5f, 11.5f, 12, 15,
            15.5f, 11.5f );
    }

    private static void DrawLayout( IconGeometry canvas, SKPaint ink )
    {
        // A panel split into a side bar and a header: the toolbar layout presets.
        canvas.DrawRoundRect( 4, 5, 16, 14, 2, 2,
            ink );

        Polyline( canvas, ink, 9.5f, 5, 9.5f, 19 );
        Polyline( canvas, ink, 9.5f, 10.5f, 20, 10.5f );
    }

    private static void DrawPin( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 8, 4 );
            path.LineTo( 16, 4 );
            path.LineTo( 14.6f, 9 );
            path.LineTo( 17, 11.5f );
            path.LineTo( 17, 14 );
            path.LineTo( 7, 14 );
            path.LineTo( 7, 11.5f );
            path.LineTo( 9.4f, 9 );
        }, close: true );

        Polyline( canvas, ink, 12, 14, 12, 21 );
    }

    private static void DrawMinimize( IconGeometry canvas, SKPaint ink ) => Polyline( canvas, ink, 3, 12, 21, 12 );

    private static void DrawClose( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 6, 6, 18, 18 );
        Polyline( canvas, ink, 18, 6, 6, 18 );
    }
}
