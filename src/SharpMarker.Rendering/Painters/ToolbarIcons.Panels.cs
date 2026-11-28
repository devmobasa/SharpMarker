using SkiaSharp;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Icons for the Properties panel and the canvas menu, drawn in the toolbar family: a 24-unit grid, 2-unit round strokes and
/// filled dots, so panel rows and toolbar buttons read as one set.
/// </summary>
internal static partial class ToolbarIcons
{
    private static Dictionary<string, Painter> WithPanelIcons( Dictionary<string, Painter> painters )
    {
        painters[InteractionTokens.ProtocolNames.RotateCcw] = ( canvas, ink ) => DrawRotate( canvas, ink, clockwise: false );
        painters[InteractionTokens.ProtocolNames.RotateCw] = ( canvas, ink ) => DrawRotate( canvas, ink, clockwise: true );
        painters[InteractionTokens.ProtocolNames.RotateReset] = DrawResetRotation;
        painters[InteractionTokens.ProtocolNames.ArrangeBack] = ( canvas, ink ) => DrawOrder( canvas, ink, up: false, toEnd: true );
        painters[InteractionTokens.ProtocolNames.ArrangeBackward] = ( canvas, ink ) => DrawOrder( canvas, ink, up: false, toEnd: false );
        painters[InteractionTokens.ProtocolNames.ArrangeForward] = ( canvas, ink ) => DrawOrder( canvas, ink, up: true, toEnd: false );
        painters[InteractionTokens.ProtocolNames.ArrangeFront] = ( canvas, ink ) => DrawOrder( canvas, ink, up: true, toEnd: true );
        painters[InteractionTokens.ProtocolNames.ObjectLock] = ( canvas, ink ) => DrawLock( canvas, ink, open: false );
        painters[InteractionTokens.ProtocolNames.ObjectUnlock] = ( canvas, ink ) => DrawLock( canvas, ink, open: true );
        painters[InteractionTokens.ProtocolNames.ObjectGroup] = DrawGroup;
        painters[InteractionTokens.ProtocolNames.ObjectUngroup] = DrawUngroup;
        painters[InteractionTokens.CommandIconKeys.ImageCrop] = DrawCrop;
        painters[InteractionTokens.ProtocolNames.MenuBackground] = DrawBackground;
        painters[InteractionTokens.ProtocolNames.MenuSelection] = DrawSelection;
        painters[InteractionTokens.ProtocolNames.ReplayPlay] = DrawReplayPlay;
        painters[InteractionTokens.ProtocolNames.ReplayPause] = DrawReplayPause;
        painters[InteractionTokens.ProtocolNames.MenuZoom] = ( canvas, ink ) => DrawMagnifier( canvas, ink, plus: true );
        painters[InteractionTokens.ProtocolNames.MenuSearch] = ( canvas, ink ) => DrawMagnifier( canvas, ink, plus: false );
        painters[InteractionTokens.ProtocolNames.MenuScenes] = DrawScenes;
        painters[InteractionTokens.ProtocolNames.MenuInsert] = DrawInsert;
        painters[InteractionTokens.ProtocolNames.MenuShare] = DrawShare;
        painters[InteractionTokens.ProtocolNames.MenuSession] = DrawFolder;
        painters[InteractionTokens.ProtocolNames.MenuHelp] = DrawHelp;
        painters[InteractionTokens.ProtocolNames.MenuSettings] = DrawSettings;
        painters[InteractionTokens.ProtocolNames.MenuAbout] = DrawAbout;
        painters[InteractionTokens.ProtocolNames.MenuReview] = DrawReview;
        painters[ProtocolNames.MenuBack] = ( canvas, ink ) => Polyline( canvas, ink, 14.5f, 6, 8.5f, 12,
            14.5f, 18 );

        painters[LocalNames.MenuChevron] = ( canvas, ink ) => Polyline( canvas, ink, 9.5f, 6, 15.5f, 12,
            9.5f, 18 );

        painters[ProtocolNames.MenuCheck] = ( canvas, ink ) => Polyline( canvas, ink, 5, 12.5f, 10, 17.5f,
            19, 7 );

        painters[InteractionTokens.ProtocolNames.MenuUp] = ( canvas, ink ) => Polyline( canvas, ink, 6, 14.5f, 12, 8.5f,
            18, 14.5f );

        painters[InteractionTokens.ProtocolNames.MenuDown] = ( canvas, ink ) => Polyline( canvas, ink, 6, 9.5f, 12, 15.5f,
            18, 9.5f );

        return painters;
    }

    /// <summary>A circular arrow open at the top; its head points the way the object turns.</summary>
    private static void DrawRotate( IconGeometry canvas, SKPaint ink, bool clockwise )
    {
        var oval = new SKRect( 5, 5.5f, 19, 19.5f );
        Stroke( canvas, ink, path => path.ArcTo( oval, clockwise ? 325 : 215, clockwise ? 300 : -300, true ) );
        var end = clockwise ? 265f : 275f;
        var x = 12 + 7 * MathF.Cos( end * MathF.PI / 180 );
        var y = 12.5f + 7 * MathF.Sin( end * MathF.PI / 180 );
        var back = clockwise ? -3.6f : 3.6f;
        Polyline( canvas, ink, x + back, y - 3.4f, x, y,
            x + back, y + 3.4f );
    }

    /// <summary>An angle whose arc returns to the level base line.</summary>
    private static void DrawResetRotation( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 15.5f, 5.5f, 5, 19,
            20, 19 );

        Stroke( canvas, ink, path => path.ArcTo( new SKRect( -4, 10, 14, 28 ), -52, 46, true ) );
        Polyline( canvas, ink, 11.4f, 15.6f, 13.9f, 18.2f,
            16.2f, 15.4f );
    }

    /// <summary>An arrow up or down; moving to the front or back ends at a bar.</summary>
    private static void DrawOrder( IconGeometry canvas, SKPaint ink, bool up, bool toEnd )
    {
        float Y( float value ) => up ? 24 - value : value;

        var tip = toEnd ? 16.5f : 19;
        Polyline( canvas, ink, 12, Y( 4 ), 12, Y( tip ) );
        Polyline( canvas, ink, 7, Y( tip - 5 ), 12, Y( tip ),
            17, Y( tip - 5 ) );

        if ( toEnd )
        {
            Polyline( canvas, ink, 6, Y( 20.5f ), 18, Y( 20.5f ) );
        }
    }

    private static void DrawLock( IconGeometry canvas, SKPaint ink, bool open )
    {
        canvas.DrawRoundRect( 5, 11, 14, 9.5f, 2, 2,
            ink );

        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 8, 11 );
            path.LineTo( 8, 7.5f );
            path.ArcTo( new SKRect( 8, 3.5f, 16, 11.5f ), 180, open ? 150 : 180, false );
            if ( !open )
            {
                path.LineTo( 16, 11 );
            }
        } );

        Dot( canvas, ink, 12, 15.75f, 1.4f );
    }

    private static void DrawGroup( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 3, 7, 3, 3,
            7, 3 );

        Polyline( canvas, ink, 17, 3, 21, 3,
            21, 7 );

        Polyline( canvas, ink, 21, 17, 21, 21,
            17, 21 );

        Polyline( canvas, ink, 7, 21, 3, 21,
            3, 17 );

        canvas.DrawRoundRect( 7, 7, 6, 6, 1, 1,
            ink );

        canvas.DrawRoundRect( 11, 11, 6, 6, 1, 1,
            ink );
    }

    private static void DrawUngroup( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 4, 4, 7, 7, 1.5f, 1.5f,
            ink );

        canvas.DrawRoundRect( 13, 13, 7, 7, 1.5f, 1.5f,
            ink );

        Polyline( canvas, ink, 14, 6, 18, 6,
            18, 10 );

        Polyline( canvas, ink, 10, 18, 6, 18,
            6, 14 );
    }

    private static void DrawCrop( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 7, 3, 7, 17,
            21, 17 );

        Polyline( canvas, ink, 3, 7, 17, 7,
            17, 21 );
    }

    /// <summary>
    /// A dashed selection frame with a pointer on its lower-right corner, so Selection reads apart from the Select tool's plain
    /// pointer. Dashes are short round-capped segments, like the rest of the family.
    /// </summary>
    private static void DrawSelection( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 3, 5, 3, 3,
            5, 3 );

        Polyline( canvas, ink, 15, 3, 17, 3,
            17, 5 );

        Polyline( canvas, ink, 3, 13, 3, 15,
            5, 15 );

        Polyline( canvas, ink, 9.5f, 3, 10.5f, 3 );
        Polyline( canvas, ink, 3, 8.5f, 3, 9.5f );
        Polyline( canvas, ink, 17, 8.5f, 17, 9.5f );
        Polyline( canvas, ink, 8.5f, 15, 9.5f, 15 );
        using var pointer = new SKPathBuilder( );
        pointer.MoveTo( 12, 10 );
        pointer.LineTo( 21, 16 );
        pointer.LineTo( 16.8f, 17 );
        pointer.LineTo( 14.6f, 21 );
        pointer.Close( );
        using var path = pointer.Detach( );
        ink.StrokeWidth = 1.5f;
        canvas.DrawPath( path, ink );
        ink.Style = SKPaintStyle.Fill;
        canvas.DrawPath( path, ink );
        ink.Style = SKPaintStyle.Stroke;
        ink.StrokeWidth = 2;
    }

    /// <summary>A board with a shaded lower half: the scene background.</summary>
    private static void DrawBackground( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 3.5f, 5, 17, 14, 2, 2,
            ink );

        canvas.Save( );
        canvas.ClipRect( new SKRect( 4.5f, 6, 19.5f, 18 ) );
        foreach ( var offset in new[] { 6f, 11f, 16f, 21f } )
        {
            Polyline( canvas, ink, offset - 4, 19, offset + 4, 11 );
        }

        canvas.Restore( );
    }

    private static void DrawMagnifier( IconGeometry canvas, SKPaint ink, bool plus )
    {
        canvas.DrawCircle( 10.5f, 10.5f, 6.5f, ink );
        Polyline( canvas, ink, 15.3f, 15.3f, 20, 20 );
        if ( plus )
        {
            Polyline( canvas, ink, 10.5f, 7.5f, 10.5f, 13.5f );
            Polyline( canvas, ink, 7.5f, 10.5f, 13.5f, 10.5f );
        }
    }

    /// <summary>A stack of slides.</summary>
    private static void DrawScenes( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 3.5f, 9, 17, 11, 2, 2,
            ink );

        Polyline( canvas, ink, 6, 5.5f, 18, 5.5f );
        Polyline( canvas, ink, 8.5f, 2.5f, 15.5f, 2.5f );
    }

    private static void DrawInsert( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 4, 4, 16, 16, 3, 3,
            ink );

        Polyline( canvas, ink, 12, 8, 12, 16 );
        Polyline( canvas, ink, 8, 12, 16, 12 );
    }

    private static void DrawShare( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 8, 10, 5, 10,
            5, 20, 19, 20, 19, 10,
            16, 10 );

        Polyline( canvas, ink, 12, 3.5f, 12, 14 );
        Polyline( canvas, ink, 8.5f, 7, 12, 3.5f,
            15.5f, 7 );
    }

    private static void DrawFolder( IconGeometry canvas, SKPaint ink ) => Stroke( canvas, ink, path =>
    {
        path.MoveTo( 3.5f, 7 );
        path.LineTo( 3.5f, 18.5f );
        path.LineTo( 20.5f, 18.5f );
        path.LineTo( 20.5f, 8.5f );
        path.LineTo( 11.5f, 8.5f );
        path.LineTo( 9.5f, 5.5f );
        path.LineTo( 3.5f, 5.5f );
    }, close: true );

    private static void DrawHelp( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawCircle( 12, 12, 9, ink );
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 9.4f, 9.6f );
            path.CubicTo( 9.4f, 8, 10.6f, 7, 12, 7 );
            path.CubicTo( 13.5f, 7, 14.6f, 8, 14.6f, 9.4f );
            path.CubicTo( 14.6f, 11.3f, 12, 11.4f, 12, 13.4f );
        } );

        Dot( canvas, ink, 12, 16.8f, 1.25f );
    }

    /// <summary>Three sliders: the settings window.</summary>
    private static void DrawSettings( IconGeometry canvas, SKPaint ink )
    {
        foreach ( var (y, knob) in new[] { (6.5f, 9f), (12f, 15.5f), (17.5f, 7.5f) } )
        {
            Polyline( canvas, ink, 4, y, 20, y );
            ink.Style = SKPaintStyle.Fill;
            canvas.DrawCircle( knob, y, 2.4f, ink );
            ink.Style = SKPaintStyle.Stroke;
        }
    }

    /// <summary>An eye: look at the image before it is saved or copied.</summary>
    private static void DrawReview( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 2.5f, 12 );
            path.CubicTo( 5, 7.5f, 8.3f, 5.5f, 12, 5.5f );
            path.CubicTo( 15.7f, 5.5f, 19, 7.5f, 21.5f, 12 );
            path.CubicTo( 19, 16.5f, 15.7f, 18.5f, 12, 18.5f );
            path.CubicTo( 8.3f, 18.5f, 5, 16.5f, 2.5f, 12 );
        }, close: true );

        canvas.DrawCircle( 12, 12, 3, ink );
    }

    private static void DrawAbout( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawCircle( 12, 12, 9, ink );
        Dot( canvas, ink, 12, 8, 1.25f );
        Polyline( canvas, ink, 12, 11.5f, 12, 16.5f );
    }
}

file static class LocalNames
{
    internal const string MenuChevron = "menu.chevron";
}
