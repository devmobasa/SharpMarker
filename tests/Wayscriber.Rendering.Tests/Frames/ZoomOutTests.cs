using System.Collections.Immutable;
using CsCheck;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;
using Wayscriber.TestSupport;

namespace Wayscriber.Rendering.Tests;

/// <summary>
/// A zoom out that shows the kept pixels scaled. The document around them is painted at the view shown, only the shapes that reach there, and
/// a slow gesture folds what it painted into the kept pixels, so that the next frames paint less.
/// </summary>
public sealed class ZoomOutTests
{
    private const int Iterations = 30;

    private const string DumpName = "zoom-out";

    /// <summary>A refresh rate that no paint keeps up with, so that every frame of a gesture is transformed and counts as slow.</summary>
    private const double Unreachable = 1_000_000;

    private const float FoldedBelow = 0.9f;

    private static readonly Backdrop Board = Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) );

    private static Gen<RedactedPiece[]> Pages => Gen
        .Select( Gen.Int[0, 8], Gen.Int[0, 300], Gen.Int[0, 200], Gen.Int[20, 160], Gen.Int[20, 120], Gen.Int[0, 11],
            ( kind, left, top, width, height, look ) => new RedactedPiece( kind, left, top, width, height, look ) )
        .Array[4, 24];

    /// <summary>The steps of a gesture: how far each zooms out, and about which point of the screen.</summary>
    private static Gen<(float Factor, int X, int Y)[]> Zooms => Gen
        .Select( Gen.Int[55, 98], Gen.Int[0, RedactedPage.Width], Gen.Int[0, RedactedPage.Height], ( percent, x, y ) => (percent / 100f, x, y) )
        .Array[1, 5];

    /// <summary>
    /// What the kept pixels leave uncovered is the whole document painted at the view shown, to the pixel, although only the shapes that reach
    /// there are painted, and whatever filters and halos read under the kept pixels. The reference is a fresh painter under the same clip.
    /// </summary>
    [Theory]
    [InlineData( 1f )]
    [InlineData( 1.25f )]
    [InlineData( 2f )]
    public void WhatAZoomOutUncoversIsTheWholeDocumentPaintedThere( float scale )
    {
        Gen
            .Select( Pages, Zooms, Gen.Bool, Gen.Bool )
            .Sample( ( pieces, zooms, live, halos ) => Exercise( pieces, zooms, live, halos, scale ), iter: Iterations, threads: 1 );
    }

    private static void Exercise( RedactedPiece[] pieces, (float Factor, int X, int Y)[] zooms, bool live, bool halos, float scale )
    {
        var page = RedactedStacks.Content( pieces, changed: false );
        var colors = halos ? page.Colors : InkColors.AsDrawn;
        var backdrop = live ? Backdrop.Live : Board;
        var view = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = live ? new( RedactedPage.Picture, true ) : null };
        view = view.ZoomAt( 2, new( RedactedPage.Width / 2f, RedactedPage.Height / 2f ) );
        var frame = ComposerTests.Frame( page.Shapes, backdrop: backdrop );
        var size = TargetPixelSize.For( view.Size, scale );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, id => page.Asset( id ), new( PressureRasters: 0 ), antialiasing: ( ) => false, colors: ( ) => colors );
        using var target = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( target, frame, view, scale, refreshHz: Unreachable );
        var kept = view;
        foreach ( var (factor, x, y) in zooms )
        {
            view = view.ZoomAt( factor, new( x, y ) );
            var result = composer.Render( target, frame, view, scale, transientView: true, refreshHz: Unreachable );
            Assert.False( result.DocumentRepainted );

            var covered = Covered( kept, view, scale, target.Info.Size );
            using var painter = new ShapePainter( text, id => page.Asset( id ), new( PressureRasters: 0 ) ) { Antialiasing = false, Colors = colors };
            using var expected = PaintedAround( covered, painter, new( id => page.Asset( id ) ), page.Shapes, backdrop, view, scale, target.Info );
            using var shown = target.Copy( );
            Cover( shown, covered );
            Cover( expected, covered );
            FramePixels.AssertSame( expected, shown, $"zoomed from {kept.Zoom} to {view.Zoom}", DumpName );

            // A slow gesture then keeps the view it showed.
            kept = view.Zoom / kept.Zoom < FoldedBelow ? view : kept;
        }
    }

    /// <summary>Where the pixels kept from one view lie in another.</summary>
    private static SKRect Covered( Viewport kept, Viewport view, float scale, SKSizeI size )
    {
        var ratio = view.Zoom / kept.Zoom;

        return SKRect.Create( scale * (view.Origin.X - ratio * kept.Origin.X), scale * (view.Origin.Y - ratio * kept.Origin.Y), size.Width * ratio,
            size.Height * ratio );
    }

    private static SKBitmap PaintedAround( SKRect covered, ShapePainter painter, ImageSource images, ImmutableArray<Shape> shapes, Backdrop backdrop,
        Viewport view, float scale, SKImageInfo info )
    {
        var painted = new SKBitmap( info );
        var document = ComposerTests
            .Frame( shapes )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        using var canvas = new SKCanvas( painted );
        canvas.Clear( SKColors.Transparent );
        canvas.ClipRect( covered, SKClipOperation.Difference );
        painter.PaintOver( backdrop, view );
        new BackdropPainter( painter, images ).Paint( canvas, backdrop, view, scale );
        painter.PaintDocument( canvas, document, view, scale );

        return painted;
    }

    private static void Cover( SKBitmap frame, SKRect covered )
    {
        using var canvas = new SKCanvas( frame );
        using var cover = new SKPaint { Color = SKColors.Black };

        canvas.DrawRect( SKRect.Inflate( covered, 1, 1 ), cover );
    }
}
