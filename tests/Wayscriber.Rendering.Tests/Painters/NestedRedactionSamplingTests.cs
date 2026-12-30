using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// A redaction samples the redactions below it as replaced into its sample, so its own pixels stay what they were when every redaction
/// replaced, even though a pixelated one on screen is drawn over the frame a faster way. The fixture is that frame from before the change.
/// Skia rounds a blur and a pixelation differently on ARM64, by up to two levels, so ARM64 has a fixture of its own. The comparison is
/// exact on both, because a redaction sampled the faster way differs by a single level.
/// </summary>
public sealed class NestedRedactionSamplingTests
{
    private const string X64Fixture = "redaction-nested-sample.png";

    private const string Arm64Fixture = "redaction-nested-sample-arm64.png";

    private const float Scale = 1;

    private const int Width = 400;

    private const int Height = 300;

    // Pixels this far inside an upper redaction show only its processed image, whatever its edge or the frame around it does.
    private const float InteriorMargin = 2;

    private static readonly Rect2 UpperBlur = new( 120, 90, 270, 200 );

    private static readonly Rect2 UpperPixelate = new( 230, 150, 350, 250 );

    private static string Fixture => RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? Arm64Fixture : X64Fixture;

    [Fact]
    public void AnUpperRedactionSamplesTheRedactionsBelowItAsReplaced( )
    {
        var asset = new AssetId( new string( 'd', 64 ) );
        var png = Wayscriber.TestSupport.ScenePngBuilder.Image( Width, Height, Wayscriber.TestSupport.PngColor.Rgba,
            ( x, y ) => new SKColor( ( byte ) (x * 3), ( byte ) (y * 5), ( byte ) ((x / 6 + y / 6) % 2 * 200) ) );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var background = new ImageBackground( asset ) { Frame = new( 0, 0, Width, Height ) };

        composer.Render( target, ComposerTests.Frame( Scene( ), background: background ), new( new( Width, Height ) ), Scale );

        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_GOLDEN_OUTPUT" ) is { } output )
        {
            using var image = SKImage.FromBitmap( target );
            Directory.CreateDirectory( output );
            File.WriteAllBytes( Path.Combine( output, Fixture ), image
                .Encode( )
                .ToArray( ) );

            return;
        }

        using var expected = SKBitmap.Decode( Path.Combine( AppContext.BaseDirectory, "Fixtures", "Rendering", Fixture ), target.Info );
        var changed = new List<string>( );
        foreach ( var upper in new[] { UpperBlur, UpperPixelate } )
        {
            for ( var y = ( int ) (upper.Top + InteriorMargin); y < upper.Bottom - InteriorMargin; y++ )
            {
                for ( var x = ( int ) (upper.Left + InteriorMargin); x < upper.Right - InteriorMargin; x++ )
                {
                    if ( target.GetPixel( x, y ) != expected.GetPixel( x, y ) )
                    {
                        changed.Add( $"({x}, {y})" );
                    }
                }
            }
        }

        Assert.Empty( changed );
    }

    // Three rotated pixelated ellipses, then a blur and a pixelation above that each sample some of them.
    private static ImmutableArray<Shape> Scene( )
    {
        var lower = Enumerable
            .Range( 0, 3 )
            .Select( index => Redaction( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, LowerBounds( index ), 0.4f + index * 0.3f ) );

        return
        [
            .. lower,
            Redaction( RedactionMode.Blur, RedactionAreaKind.Rectangle, UpperBlur, 0 ),
            Redaction( RedactionMode.Pixelate, RedactionAreaKind.Rectangle, UpperPixelate, 0 )
        ];
    }

    private static Rect2 LowerBounds( int index )
    {
        var left = 100.4f + index * 70.3f;
        var top = 80.7f + index * 30.2f;

        return new( left, top, left + 110.6f, top + 80.3f );
    }

    private static RedactionShape Redaction( RedactionMode mode, RedactionAreaKind area, Rect2 bounds, float rotation ) =>
        RedactionPaintingTests.Shape( mode ) with
        {
            Placement = new( new( bounds.Left, bounds.Top ), rotation ),
            Area = new( area, new( bounds.Width, bounds.Height ) ),
            Strength = 30
        };
}
