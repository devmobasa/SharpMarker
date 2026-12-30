using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// A target buffer wiped outside the composer, as a capture frame or fresh attachment leaves it, is repainted in full from the retained
/// document raster without repainting unchanged document shapes, and the full target damage fans out to the other rotating buffers.
/// </summary>
public sealed class TargetFullRepaintTests
{
    private const string DumpName = "target-full-repaint";

    /// <summary>
    /// A refresh rate that no paint keeps up with, so that a transient view never chooses to repaint the document sharp. That choice comes
    /// from measured paint time, and on a fast machine it repaints the whole document, which is not what these steps check.
    /// </summary>
    private const double Unreachable = 1_000_000;

    private enum ActionKind
    {
        EraseAndForceTarget,
        MoveShape,
        MoveChrome,
        Pan,
        EraseWithTransientView
    }

    private readonly record struct Step( ActionKind Kind, int Amount, int TargetIndex );

    [Theory]
    [InlineData( 1f, SKColorType.Rgba8888 )]
    [InlineData( 1.5f, SKColorType.Bgra8888 )]
    [InlineData( 2f, SKColorType.Bgra8888 )]
    public void GeneratedTargetErasesRepaintTargetsWithoutRepaintingUnchangedDocuments( float scale, SKColorType color )
    {
        Gen
            .Select( Gen.Enum<ActionKind>( ), Gen.Int[1, 30], Gen.Int[0, 2], ( kind, amount, target ) => new Step( kind, amount, target ) )
            .Array[6, 20]
            .Sample( steps => Exercise( steps, scale, color ), iter: 25 );
    }

    private static void Exercise( Step[] steps, float scale, SKColorType color )
    {
        var width = ( int ) (400 * scale);
        var height = ( int ) (300 * scale);
        var full = new Rect2( 0, 0, width, height );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var info = new SKImageInfo( width, height, color, SKAlphaType.Premul );
        using var expected = new SKBitmap( info );
        var targets = new[] { new SKBitmap( info ), new SKBitmap( info ), new SKBitmap( info ) };
        try
        {
            var shapes = ImmutableArray.Create<Shape>(
                ComposerTests.Box( 50, 60, new( 210, 40, 80 ) ),
                ComposerTests.Box( 180, 120, new( 40, 130, 200 ) ) );

            var chromeX = 20f;
            var viewport = new Viewport( new( 400, 300 ) );
            var backdrop = new Backdrop( new( 242, 238, 230 ), null );

            var initial = BuildFrame( shapes, chromeX, backdrop );
            foreach ( var target in targets )
            {
                composer.Render( target, initial, viewport, scale, refreshHz: Unreachable );
            }

            foreach ( var step in steps )
            {
                var target = targets[step.TargetIndex];
                var forceTarget = false;
                var transient = false;
                var documentUnchanged = false;

                switch ( step.Kind )
                {
                    case ActionKind.EraseAndForceTarget:
                        Erase( target, SKColors.Transparent );
                        forceTarget = true;
                        documentUnchanged = true;

                        break;
                    case ActionKind.MoveShape:
                        var box = ( RectangleShape ) shapes[0];
                        shapes = shapes.SetItem( 0, box with { Placement = new( new( 30 + step.Amount * 5, 50 + step.Amount * 3 ), 0 ) } );

                        break;
                    case ActionKind.MoveChrome:
                        chromeX = 10 + step.Amount * 8;

                        break;
                    case ActionKind.Pan:
                        viewport = viewport with { Pan = new( step.Amount * 2, step.Amount ) };

                        break;
                    case ActionKind.EraseWithTransientView:
                        Erase( target, SKColors.Magenta );
                        forceTarget = true;
                        transient = true;
                        documentUnchanged = true;

                        break;
                }

                var frame = BuildFrame( shapes, chromeX, backdrop );
                var result = composer.Render( target, frame, viewport, scale, transientView: transient, refreshHz: Unreachable, forceFullTarget: forceTarget );
                RenderFresh( expected, frame, viewport, scale );

                FramePixels.AssertSame( expected, target, $"Target-only full repaint at scale {scale} after {step}", DumpName );
                if ( documentUnchanged )
                {
                    Assert.Equal( [full], result.Regions );
                    Assert.Empty( result.DocumentRegions );
                    Assert.False( result.DocumentRepainted );
                }
            }
        }
        finally
        {
            foreach ( var target in targets )
            {
                target.Dispose( );
            }
        }
    }

    private static ImmutableArray<DisplayNode> BuildFrame( ImmutableArray<Shape> shapes, float chromeX, Backdrop backdrop )
    {
        var chip = new DisplayNode( new( NodeLayer.Chrome, "chip", 0 ), new( chromeX, 20, chromeX + 44, 64 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Swatch, "" ) { Color = new( 30, 140, 90 ) } );

        return ComposerTests.Frame( shapes, chip, backdrop: backdrop );
    }

    private static void Erase( SKBitmap target, SKColor fill )
    {
        using var canvas = new SKCanvas( target );
        canvas.Clear( fill );
    }

    private static void RenderFresh( SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport viewport, float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        composer.Render( target, frame, viewport, scale, forceFull: true );
    }
}
