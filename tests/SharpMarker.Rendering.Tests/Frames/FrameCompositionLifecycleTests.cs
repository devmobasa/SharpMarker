using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class FrameCompositionLifecycleTests
{

    [Fact]
    public void ReleasingATargetRetiresItsCanvasAndReusingItStartsWithFullDamage( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = new SKBitmap( );
        var released = 0;
        var info = new SKImageInfo( 400, 300, SKColorType.Rgba8888, SKAlphaType.Premul );
        var address = System.Runtime.InteropServices.Marshal.AllocHGlobal( info.BytesSize );
        Assert.True( pixels.InstallPixels( info, address, info.RowBytes, ( pointer, _ ) =>
        {
            released++;
            System.Runtime.InteropServices.Marshal.FreeHGlobal( pointer );
        } ) );

        var viewport = new Viewport( new( 400, 300 ) );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 20, 70 )] );
        composer.Render( pixels, frame, viewport );
        Assert.Null( composer.Render( pixels, frame, viewport )
            .DeviceDamage );

        Assert.True( composer.ReleaseTarget( pixels ) );
        Assert.False( composer.ReleaseTarget( pixels ) );
        Assert.Equal( new Rect2( 0, 0, 400, 300 ), composer.Render( pixels, frame, viewport )
            .DeviceDamage );

        Assert.Equal( new SKColor( 200, 20, 80 ), pixels.GetPixel( 40, 90 ) );
        Assert.True( composer.ReleaseTarget( pixels ) );
        Assert.Equal( 0, released );
        pixels.Dispose( );
        Assert.Equal( 1, released );
    }

    [Theory]
    [InlineData( "view" )]
    [InlineData( "edit" )]
    [InlineData( "erase" )]
    public void WarmSceneChangesDoNotAllocateSceneSizedRetentionOrEraseEnumerators( string change )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var shapes = Enumerable
            .Range( 0, 10_000 )
            .Select( i => ( Shape ) ComposerTests.Box( 30 + i % 100 * 100, 70 + i / 100 * 100 ) )
            .ToImmutableArray( );

        var basis = ComposerTests.Frame( shapes );
        var visual = ( DocumentVisual ) basis[1].Payload;
        var erased = ImmutableStack<ShapeId>.Empty;
        for ( var i = 100; i < 200; i++ )
        {
            erased = erased.Push( shapes[i].Id );
        }

        var changed = visual.Nodes.SetItem( 0, visual.Nodes[0] with { Payload = shapes[0] with { Style = shapes[0].Style with { Opacity = 0.5f } } } );
        var frames = new[]
        {
            basis,
            basis.SetItem( 1,
                basis[1] with
                {
                    Payload = new DocumentVisual( change == "edit" ? changed : visual.Nodes, change == "erase" ? new EraseVisual( erased ) : null )
                } )
        };

        var view = new Viewport( new( 400, 300 ) );
        var views = new[] { view, change == "view" ? view.ZoomAt( 1.01f, new( 200, 150 ) ) : view };
        for ( var i = 0; i < 6; i++ )
        {
            composer.Render( pixels, frames[i % 2], views[i % 2] );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var i = 0; i < 6; i++ )
            {
                composer.Render( pixels, frames[i % 2], views[i % 2] );
            }
        } );

        Assert.True( bytes < 120_000, $"{change}: {bytes} bytes for six warm frames" );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedPaintRestoresReusedCanvasClipsAndTransforms( bool chrome )
    {
        var fail = true;
        var failure = new IOException( "decode interrupted" );
        var data = ScenePngBuilder.Image( 40, 40, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ =>
        {
            if ( fail )
            {
                throw failure;
            }

            return data;
        } );
        using var pixels = ComposerTests.Target( );
        using var expected = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var box = ComposerTests.Box( 30, 70 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 170 ), 0.4f ),
            Size = new( 40, 40 ),
            Style = box.Style,
            Asset = new( new string( 'a', 64 ) )
        };

        var frame = ComposerTests.Frame( [box, image] );
        var bad = frame;
        if ( chrome )
        {
            bad = ComposerTests
                .Frame( [box] )
                .Add( new( new( NodeLayer.Chrome, "bad", 0 ), new( 200, 200, 230, 230 ), NodeSpace.Screen, new object( ) ) );
        }

        if ( chrome )
        {
            var error = Assert.Throws<ArgumentException>( ( ) => composer.Render( pixels, bad, view ) );
            Assert.Equal( "Unsupported chrome payload.", error.Message );
        }
        else
        {
            var error = Assert.Throws<IOException>( ( ) => composer.Render( pixels, bad, view ) );
            Assert.Same( failure, error );
        }

        fail = false;
        composer.Render( pixels, frame, view, forceFull: true );
        using var referenceText = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var reference = new FrameComposer( referenceText, _ => data );
        reference.Render( expected, frame, view, forceFull: true );
        Assert.Equal( expected.Bytes, pixels.Bytes );
    }

    [Fact]
    public void APaintThatThrowsPartWayIsRepaintedInFullByTheNextFrameThoughNothingForcesIt( )
    {
        var fail = false;
        var data = ScenePngBuilder.Image( 40, 40, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ =>
        {
            if ( fail )
            {
                throw new IOException( "decode interrupted" );
            }

            return data;
        } );
        using var pixels = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 170 ), 0 ),
            Size = new( 40, 40 ),
            Style = ComposerTests.Box( 0, 0 ).Style,
            Asset = new( new string( 'a', 64 ) )
        };

        var frame = ComposerTests.Frame( [image, ComposerTests.Box( 30, 70 )] );
        composer.Render( pixels, frame, view );

        // New pixels repaint the whole raster: it is cleared, and the image, painted first, fails to decode before the box is painted.
        fail = true;
        composer.InvalidateImages( image.Asset );
        Assert.Throws<IOException>( ( ) => composer.Render( pixels, frame, view ) );

        fail = false;
        composer.Render( pixels, frame, view );
        AssertRendersAsAFreshComposer( text, data, frame, view, pixels );
    }

    [Fact]
    public void APanThatThrowsBeforeItSettlesIsRepaintedInFullByTheNextFrame( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var view = new Viewport( new( 400, 300 ) );
        var panned = view.MoveBoard( new( 10, 0 ) );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 30, 70 )] );
        var bad = frame.Add( new( new( NodeLayer.Chrome, "bad", 0 ), new( 200, 200, 230, 230 ), NodeSpace.Screen, new object( ) ) );
        composer.Render( pixels, frame, view );

        // The raster is moved by whole pixels and its exposed strip painted before the chrome fails, so its view is never settled.
        Assert.Throws<ArgumentException>( ( ) => composer.Render( pixels, bad, panned ) );

        composer.Render( pixels, frame, panned );
        AssertRendersAsAFreshComposer( text, [], frame, panned, pixels );
    }

    private static void AssertRendersAsAFreshComposer( SkiaTextLayoutEngine text, byte[] data, ImmutableArray<DisplayNode> frame, Viewport view,
        SKBitmap actual )
    {
        using var expected = ComposerTests.Target( );
        using var reference = new FrameComposer( text, _ => data );
        reference.Render( expected, frame, view, forceFull: true );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }
}
