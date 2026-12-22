using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>What is written on a control filled with the accent stays readable, whether the accent is dark or as light as yellow.</summary>
public sealed class AccentInkPaintingTests
{
    /// <summary>The contrast that text needs against what it is written on.</summary>
    private const double TextContrast = 4.5;

    /// <summary>The contrast that a focus ring needs against the panel around it.</summary>
    private const double RingContrast = 3;

    private const int MinimumInkPixels = 8;

    private const int OutputPixels = 400;

    private static readonly Rgba Yellow = new( 255, 214, 10 );

    private static readonly Rgba Teal = new( 45, 212, 191 );

    private static readonly Rgba Blue = new( 37, 99, 235 );

    private static readonly SKRectI Button = new( 40, 40, 160, 72 );

    public static TheoryData<Rgba, bool> Accents => new( )
    {
        { Yellow, false },
        { Teal, false },
        { Blue, true }
    };

    [Theory]
    [MemberData( nameof( Accents ) )]
    public void AChosenSegmentIsReadable( Rgba accent, bool light )
    {
        using var pixels = PaintButton( accent, light, new( WidgetKinds.Button, "Regular" ) { Look = WidgetLook.Segment, Checked = true } );

        AssertReadable( pixels, SKRectI.Inflate( Button, -8, -8 ), accent );
    }

    [Theory]
    [MemberData( nameof( Accents ) )]
    public void AnOpenDropDownIsReadable( Rgba accent, bool light )
    {
        var widget = new WidgetVisual( WidgetKinds.Button, "Pen feel" ) { Look = WidgetLook.Pill, Opens = true, Checked = true };
        using var pixels = PaintButton( accent, light, widget );

        AssertReadable( pixels, SKRectI.Inflate( Button, -8, -8 ), accent );
    }

    [Theory]
    [MemberData( nameof( Accents ) )]
    public void TheCurrentToolOfTheRadialMenuIsReadable( Rgba accent, bool light )
    {
        var center = new Point2( OutputPixels / 2, OutputPixels / 2 );
        var tool = new RadialChoiceVisual( "Pen", CommandIds.ToolPen, null, Active: true, Hovered: false, Opens: false );
        var menu = new RadialMenuVisual( center, [tool], null, [], [], null, CommandIds.ToolPen, new( 255, 64, 64 ), false );

        using var pixels = Paint( accent, light, new( 0, 0, OutputPixels, OutputPixels ), menu );

        var middle = RadialMenuLayout.At( center, 0, (RadialMenuLayout.ToolRingInnerRadius + RadialMenuLayout.ToolRingOuterRadius) / 2 );
        AssertReadable( pixels, SKRectI.Create( ( int ) middle.X - 16, ( int ) middle.Y - 18, 32, 36 ), accent );
    }

    [Theory]
    [MemberData( nameof( Accents ) )]
    public void TheFocusRingOfAChosenSegmentStandsOutFromThePanel( Rgba accent, bool light )
    {
        var widget = new WidgetVisual( WidgetKinds.Button, "Regular", Focused: true ) { Look = WidgetLook.Segment, Checked = true };
        using var pixels = PaintButton( accent, light, widget );

        // The segment's plate starts four pixels below its cell, and the ring lies on the two rows above the plate.
        var ring = pixels.GetPixel( Button.MidX, Button.Top + 3 );
        var panel = pixels.GetPixel( 0, 0 );

        Assert.True( Contrast( ring, panel ) >= RingContrast, $"The ring {ring} is lost on the panel {panel}." );
    }

    private static void AssertReadable( SKBitmap pixels, SKRectI area, Rgba accent )
    {
        var ground = new SKColor( accent.R, accent.G, accent.B );
        var onAccent = 0;
        var ink = 0;
        for ( var y = area.Top; y < area.Bottom; y++ )
        {
            for ( var x = area.Left; x < area.Right; x++ )
            {
                var pixel = pixels.GetPixel( x, y );
                onAccent += pixel == ground ? 1 : 0;
                ink += Contrast( pixel, ground ) >= TextContrast ? 1 : 0;
            }
        }

        Assert.True( onAccent > 0, "The control is not filled with the accent." );
        Assert.True( ink >= MinimumInkPixels, $"Only {ink} pixels stand out from the accent {ground}." );
    }

    private static SKBitmap PaintButton( Rgba accent, bool light, WidgetVisual widget ) =>
        Paint( accent, light, new( Button.Left, Button.Top, Button.Right, Button.Bottom ), widget );

    private static SKBitmap Paint( Rgba accent, bool light, Rect2 bounds, object payload )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };
        painter.SetAccent( accent );

        var pixels = new SKBitmap( OutputPixels, OutputPixels, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( light ? ChromePalette.Light.Panel : ChromePalette.Dark.Panel );
        painter.Paint( canvas, new( new( NodeLayer.Chrome, "accent-ink", 0 ), bounds, NodeSpace.Screen, payload ) );

        return pixels;
    }

    private static double Contrast( SKColor first, SKColor second ) =>
        ChromeAccent.Contrast( new( first.Red, first.Green, first.Blue ), new( second.Red, second.Green, second.Blue ) );
}
