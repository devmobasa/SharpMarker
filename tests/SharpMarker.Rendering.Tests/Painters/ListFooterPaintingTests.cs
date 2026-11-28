using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Help, the palette, the canvas menu and the sessions panel end in the same footer: a rule, then one line of keys or of the reason a row
/// is off, in the secondary ink, quieter than the rows and readable in both themes.
/// </summary>
public sealed class ListFooterPaintingTests
{
    private const int Width = 800;

    private const int Height = 600;

    private const int Scale = 2;

    /// <summary>Long enough for the palette to finish landing.</summary>
    private const int LandedMs = 1100;

    private const int InkTolerance = 4;

    /// <summary>How far in from the footer's edges its text is looked for, clear of the rule and the panel's rim and shadow, in points.</summary>
    private const float EdgeInset = 2;

    /// <summary>A point along the footer's rule, in from its left end, in points.</summary>
    private const float RuleProbe = 12;

    [Theory]
    [InlineData( "help:footer", false )]
    [InlineData( "palette:hint", false )]
    [InlineData( "menu:footer", false )]
    [InlineData( "sessions:footer", false )]
    [InlineData( "help:footer", true )]
    [InlineData( "palette:hint", true )]
    [InlineData( "menu:footer", true )]
    [InlineData( "sessions:footer", true )]
    public void AListFooterIsOneLineInTheSecondaryInkUnderARule( string footer, bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        using var bitmap = new SKBitmap( Width * Scale, Height * Scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        var nodes = Open( footer, text );
        var node = nodes.Single( item => item.Key.Owner == footer );
        var palette = light ? ChromePalette.Light : ChromePalette.Dark;

        composer.Render( bitmap, nodes, new( new( Width, Height ) ), Scale );

        var ink = Inkiest( bitmap, node.Bounds, light );
        Assert.True( IsNear( ink, palette.Soft ), $"The footer's text is {ink}, not the secondary ink {palette.Soft}." );
        Assert.NotEqual( palette.Panel, bitmap.GetPixel( ( int ) ((node.Bounds.Left + RuleProbe) * Scale), ( int ) (node.Bounds.Top * Scale) ) );
    }

    private static ImmutableArray<DisplayNode> Open( string footer, SkiaTextLayoutEngine text )
    {
        var time = new ManualTimeProvider( );
        var app = new InteractionController( new AppConfig( ), time, text, new( Width, Height ) );
        switch ( footer )
        {
            case "help:footer":
                app.Execute( CommandNames.ToggleHelp );

                break;
            case "sessions:footer":
                app.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: false ) );
                app.Execute( CommandNames.OpenSessionPanel );

                break;
            case "palette:hint":
                app.Execute( CommandNames.OpenCommandPalette );
                time.Advance( TimeSpan.FromMilliseconds( LandedMs ) );

                break;
            default:
                app.Handle( new PointerButton( 0, new( 250, 180 ), MouseButton.Right, true, Modifiers.None ) );

                break;
        }

        return app.Build( );
    }

    /// <summary>The pixel of the footer's text furthest from the panel: the lightest on the dark panel, the darkest on the light one.</summary>
    private static SKColor Inkiest( SKBitmap bitmap, Rect2 footer, bool light )
    {
        var inkiest = light ? SKColors.White : SKColors.Black;
        for ( var y = ( int ) ((footer.Top + EdgeInset) * Scale); y < ( int ) ((footer.Bottom - EdgeInset) * Scale); y++ )
        {
            for ( var x = ( int ) ((footer.Left + EdgeInset) * Scale); x < ( int ) ((footer.Right - EdgeInset) * Scale); x++ )
            {
                var pixel = bitmap.GetPixel( x, y );
                if ( pixel.Alpha == byte.MaxValue && IsInkier( pixel, inkiest, light ) )
                {
                    inkiest = pixel;
                }
            }
        }

        return inkiest;
    }

    private static bool IsInkier( SKColor pixel, SKColor than, bool light ) =>
        light ? Lightness( pixel ) < Lightness( than ) : Lightness( pixel ) > Lightness( than );

    private static int Lightness( SKColor pixel ) => pixel.Red + pixel.Green + pixel.Blue;

    private static bool IsNear( SKColor actual, SKColor expected ) => Math.Abs( actual.Red - expected.Red ) <= InkTolerance &&
                                                                    Math.Abs( actual.Green - expected.Green ) <= InkTolerance &&
                                                                    Math.Abs( actual.Blue - expected.Blue ) <= InkTolerance;
}
