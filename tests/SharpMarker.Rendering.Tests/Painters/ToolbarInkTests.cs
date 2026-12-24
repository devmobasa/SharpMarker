using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Measures rendered ink independently of the icon geometry and the approved screenshots.</summary>
public sealed partial class ToolbarInkTests( ITestOutputHelper output )
{
    private const float StandardInkPixels = 16;

    private const float MinimumHeightRatio = 0.7f;

    private const int MinimumInkContrast = 96;

    private const float CaptionBandPixels = 10;

    private const string ScreenshotFolder = "WAYSCRIBER_SCREENSHOT_OUTPUT";

    private static readonly Size2 WideOutput = new( 1920, 180 );

    public static TheoryData<ToolbarLayout, bool, float, int, bool> Cases
    {
        get
        {
            var cases = new TheoryData<ToolbarLayout, bool, float, int, bool>( );
            foreach ( var layout in Enum.GetValues<ToolbarLayout>( ) )
            {
                foreach ( var light in new[] { false, true } )
                {
                    foreach ( var scale in new[] { 1f, 2f, 5f / 3f } )
                    {
                        foreach ( var width in new[] { 1920, 460, 240, 160 } )
                        {
                            cases.Add( layout, light, scale, width, false );
                            cases.Add( layout, light, scale, width, true );
                        }
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void ToolbarInkHasOneSizeAndCentreAndStaysInsideItsButton( ToolbarLayout layout, bool light, float scale, int width, bool hints )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text ) { Light = light };
        var app = Start( layout, width, hints, text );
        var nodes = app.Build( ).Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).ToArray( );
        SaveToolbar( painter, nodes, layout, light, scale, width, hints );
        var failures = new System.Collections.Generic.List<string>( );
        foreach ( var node in nodes )
        {
            if ( node.Payload is not WidgetVisual widget || widget.Kind == WidgetKind.Panel )
            {
                continue;
            }

            if ( widget.IconKey is not null )
            {
                MeasureIcon( painter, node, widget, scale, failures );
                if ( widget.Look == WidgetLook.PresetSlot )
                {
                    AssertBadges( painter, node, widget, scale );
                }
            }
            else if ( widget.Look == WidgetLook.PresetSlot )
            {
                MeasurePlaceholder( painter, node, widget, scale, failures );
            }
        }

        Assert.True( failures.Count == 0, string.Join( Environment.NewLine, failures ) );
        AssertSpacing( painter, nodes, scale, width );
    }

    private void MeasureIcon( ChromePainter painter, DisplayNode node, WidgetVisual widget, float scale,
        System.Collections.Generic.List<string> failures )
    {
        var empty = widget with
        {
            IconKey = null,
            Label = "",
            Opens = false,
            Shortcut = null
        };

        var icon = widget with { Label = "", Opens = false };
        var ink = DifferenceBounds( painter, node with { Payload = icon }, node with { Payload = empty }, scale );
        var center = node.Bounds.Center;
        var dx = ink.MidX - center.X * scale;
        var dy = ink.MidY - center.Y * scale;
        var size = MathF.Max( ink.Width, ink.Height );

        output.WriteLine( $"{node.Key.Owner}: {ink.Width:0.##}×{ink.Height:0.##}, centre Δ({dx:0.##},{dy:0.##}) device px" );

        var tolerance = scale == 1 ? 0.5f : 1f;
        if ( MathF.Abs( dx ) > tolerance || MathF.Abs( dy ) > tolerance || MathF.Abs( size - StandardInkPixels * scale ) > 2 * tolerance )
        {
            failures.Add( $"{node.Key.Owner}: ink {ink}, centre Δ({dx},{dy}), expected size {StandardInkPixels * scale}" );
        }

        if ( !IsThinSymbol( widget.IconKey! ) && ink.Height < StandardInkPixels * MinimumHeightRatio * scale )
        {
            failures.Add( $"{node.Key.Owner}: ink height {ink.Height} is too small" );
        }

        AssertInside( ink, node.Bounds, scale );
    }

    private void MeasurePlaceholder( ChromePainter painter, DisplayNode node, WidgetVisual widget, float scale,
        System.Collections.Generic.List<string> failures )
    {
        var ink = DifferenceBounds( painter, node, node with { Payload = widget with { Label = "" } }, scale );
        var dy = ink.MidY - node.Bounds.Center.Y * scale;
        output.WriteLine( $"{node.Key.Owner}: placeholder {ink.Width}×{ink.Height}, centre ΔY {dy:0.##}" );
        if ( MathF.Abs( dy ) > (scale == 1 ? 0.5f : 1f) )
        {
            failures.Add( $"{node.Key.Owner}: placeholder centre ΔY {dy}" );
        }

        AssertInside( ink, node.Bounds, scale );
    }

    /// <summary>Symbols that are flat by meaning: the minimise bar and the horizontal ellipsis of More.</summary>
    private static bool IsThinSymbol( string key ) => key is "chrome.minimize" or "history.more";

    private static InteractionController Start( ToolbarLayout layout, int width, bool hints, ITextLayoutEngine text )
    {
        var toolbar = new ToolbarConfig { Layout = layout, IdleFade = false, ShortcutHints = hints };
        var config = new AppConfig { Toolbar = toolbar, Ui = new( ) { ReducedMotion = ReducedMotion.On } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( width, 800 ) );
        app.Execute( PresetSlotCommands.Save( 1 ) );
        app.Execute( CommandNames.EnterRectangleMode );
        app.Execute( PresetSlotCommands.Save( 2 ) );
        app.Execute( CommandNames.EnterHighlighterMode );
        app.Execute( PresetSlotCommands.Save( 5 ) );

        return app;
    }

    private static void AssertInside( SKRect ink, Rect2 button, float scale )
    {
        Assert.True( ink.Left >= button.Left * scale && ink.Right <= button.Right * scale &&
                     ink.Top >= button.Top * scale && ink.Bottom <= button.Bottom * scale, $"Ink {ink} outside {button} at {scale}" );
    }

    private static SKRect DifferenceBounds( ChromePainter painter, DisplayNode actual, DisplayNode empty, float scale )
    {
        using var ink = Paint( painter, [actual], scale );
        using var background = Paint( painter, [empty], scale );
        var bounds = SKRect.Empty;
        var found = false;
        var bottom = actual.Bounds.Bottom + 2;
        if ( actual.Payload is WidgetVisual { Shortcut.Length: > 0 } )
        {
            // The production caption path still runs; only its text band is excluded from the icon measurement.
            bottom = actual.Bounds.Bottom - CaptionBandPixels;
        }

        for ( var y = Math.Max( 0, ( int ) MathF.Floor( actual.Bounds.Top * scale ) - 2 );
              y < Math.Min( ink.Height, ( int ) MathF.Floor( bottom * scale ) ); y++ )
        {
            for ( var x = Math.Max( 0, ( int ) MathF.Floor( actual.Bounds.Left * scale ) - 2 );
                  x < Math.Min( ink.Width, ( int ) MathF.Ceiling( actual.Bounds.Right * scale ) + 2 ); x++ )
            {
                if ( ColorDistance( ink.GetPixel( x, y ), background.GetPixel( x, y ) ) < MinimumInkContrast )
                {
                    continue;
                }

                var pixel = new SKRect( x, y, x + 1, y + 1 );
                bounds = found ? SKRect.Union( bounds, pixel ) : pixel;
                found = true;
            }
        }

        Assert.True( found, actual.Key.Owner );

        return bounds;
    }

    private static int ColorDistance( SKColor a, SKColor b ) =>
        Math.Max( Math.Abs( a.Alpha - b.Alpha ),
            Math.Max( Math.Abs( a.Red * a.Alpha - b.Red * b.Alpha ),
                Math.Max( Math.Abs( a.Green * a.Alpha - b.Green * b.Alpha ), Math.Abs( a.Blue * a.Alpha - b.Blue * b.Alpha ) ) ) / byte.MaxValue );

    private static SKBitmap Paint( ChromePainter painter, IEnumerable<DisplayNode> nodes, float scale )
    {
        var bitmap = new SKBitmap( ( int ) MathF.Ceiling( WideOutput.Width * scale ), ( int ) MathF.Ceiling( WideOutput.Height * scale ) );
        bitmap.Erase( SKColors.Transparent );
        using var canvas = new SKCanvas( bitmap );
        canvas.Scale( scale );
        foreach ( var node in nodes )
        {
            painter.Paint( canvas, node );
        }

        return bitmap;
    }

    private static void SaveToolbar( ChromePainter painter, DisplayNode[] nodes, ToolbarLayout layout, bool light, float scale, int width, bool hints )
    {
        if ( Environment.GetEnvironmentVariable( ScreenshotFolder ) is not { } folder )
        {
            return;
        }

        Directory.CreateDirectory( folder );
        using var bitmap = Paint( painter, nodes, scale );
        using var png = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        var theme = light ? "light" : "dark";
        var display = hints ? "keys" : "icons";
        var name = string.Create( CultureInfo.InvariantCulture, $"toolbar-{layout}-{theme}-{scale:0.###}-{width}-{display}.png" );
        File.WriteAllBytes( Path.Combine( folder, name ), png.ToArray( ) );
    }
}
