using SharpMarker.Domain;
using SharpMarker.Rendering;

namespace SharpMarker.Rendering.Tests;

public sealed class CheckpointRenderingTests
{
    [Fact]
    public void FailedPreviewPaintingDoesNotQuarantineTheSavedSourceAfterCancel( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var failures = 0;
        using var composer = new FrameComposer( text, _ => throw new IOException( "preview asset failed" ), onShapeFailure: ( _, _ ) => failures++ );
        using var target = ComposerTests.Target( );
        var box = ComposerTests.Box( 100, 100 );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [box] ), viewport );
        var saved = target.Bytes;
        var image = new ImageShape
        {
            Id = box.Id,
            Placement = box.Placement,
            Style = box.Style,
            Asset = new( new string( 'a', 64 ) ),
            Size = box.Size
        };

        composer.Render( target, ComposerTests.Frame( [box], preview: new ReplaceVisual( image ) ), viewport );
        composer.Render( target, ComposerTests.Frame( [box] ), viewport, forceFull: true );
        Assert.Equal( 1, failures );
        Assert.Equal( saved, target.Bytes );
    }

    [Fact]
    public void InvalidPreviewIsQuarantinedWithoutHidingTheSavedShapeOrOtherShapes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var failures = 0;
        using var composer = new FrameComposer( text, onShapeFailure: ( _, _ ) => failures++ );
        using var target = ComposerTests.Target( );
        var box = ComposerTests.Box( 220, 180 );
        var other = ComposerTests.Box( 100, 100 );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [box, other] ), viewport );
        var preview = new StyleVisual( new HashSet<ShapeId> { box.Id }, new( "stroke" ), new PropertyValue.Color( null ) );
        var frame = ComposerTests.Frame( [box, other], preview: preview );
        composer.Render( target, frame, viewport );
        composer.Render( target, frame, viewport, forceFull: true );
        Assert.Equal( 1, failures );
        Assert.Equal( new SkiaSharp.SKColor( 200, 20, 80 ), target.GetPixel( 110, 110 ) );
        Assert.Equal( new SkiaSharp.SKColor( 200, 20, 80 ), target.GetPixel( 240, 190 ) );
    }

    [Fact]
    public void AThrowingImageIsQuarantinedWithoutLosingOtherPaintedShapes( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var attempts = 0;
        using var composer = new FrameComposer( text, _ =>
        {
            attempts++;

            throw new IOException( "damaged image" );
        }, onShapeFailure: ( _, _ ) => { } );

        using var target = ComposerTests.Target( );
        var box = ComposerTests.Box( 220, 180 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 80 ), 0 ),
            Style = box.Style,
            Asset = new( new string( 'a', 64 ) ),
            Size = new( 50, 50 )
        };

        var viewport = new Viewport( new( 400, 300 ) );
        var frame = ComposerTests.Frame( [image, box] );
        composer.Render( target, frame, viewport );
        composer.Render( target, frame, viewport, forceFull: true );
        Assert.Equal( 1, attempts );
        Assert.Equal( new SkiaSharp.SKColor( 200, 20, 80 ), target.GetPixel( 240, 190 ) );
    }
}
