using System.Text.Json;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Localization;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed partial class CaptureBundleWriterTests
{
    [Theory]
    [InlineData( 0.5f, 18, false )]
    [InlineData( 1, 28, false )]
    [InlineData( 1.5f, 42, false )]
    [InlineData( 2, 56, false )]
    [InlineData( 2, 56, true )]
    [InlineData( 3, 64, false )]
    public void PublishedBadgesFollowOutputScaleAndTheCleanImageKeepsTheDesktop( float scale, int diameter, bool report )
    {
        const int Width = 200;
        const int Height = 140;
        var desktop = FakeDesktopCapture.Solid( ( int ) (Width * scale), ( int ) (Height * scale), 255, 0, 0 );
        var original = Sample( );
        var box = Assert.IsType<RectangleShape>( original.Document.Active.Shapes[0] ) with { Placement = new( new( 130, 70 ), 0 ) };
        var scene = original.Document.Active with { Shapes = [box] };
        var snapshot = original with { Document = original.Document with { Scenes = [scene] } };
        var diagnostics = report ? new CaptureReportDetails( "debug info", "recent refusal" ) : null;

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, snapshot, new( new( Width, Height ) ), null,
            _ => null, UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: diagnostics );

        using var image = SKBitmap.Decode( bundle.Image );
        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var top = manifest.RootElement.GetProperty( "marks" )[0].GetProperty( "pixels" ).GetProperty( "top" ).GetSingle( );
        var reach = ( int ) MathF.Floor( top ) - FirstMarkedRow( image );
        Assert.InRange( reach, diameter - 1, diameter );

        var clean = Path.Combine( bundle.Bundle, "image-clean.png" );
        if ( !report )
        {
            Assert.Equal( CapturePixels.Png( desktop ), File.ReadAllBytes( clean ) );
        }
    }

    [Fact]
    public void LiveBundleWithoutVerifiedFrozenDesktopStillResolvesDrawingImages( )
    {
        var desktop = FakeDesktopCapture.Solid( 120, 90, 255, 0, 0 );
        var picturePng = ScenePngBuilder.Image( 20, 20, PngColor.Rgba, ( _, _ ) => SKColors.Lime );
        var pictureId = new AssetId( new string( 'a', 64 ) );
        var session = Session.Create( );
        var picture = new ImageShape
        {
            Id = ShapeId.New( ),
            Asset = pictureId,
            Placement = new( new( 30, 20 ), 0 ),
            Size = new( 20, 20 ),
            Style = session.Tools.StyleFor( Tool.Image )
        };

        session = session with
        {
            Document = session.Document with
            {
                Assets = session.Document.Assets.Add( pictureId, new( pictureId, "image/png", 20, 20, picturePng.Length ) ),
                Scenes = [session.Document.Active with { Shapes = [picture] }]
            }
        };

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which image?", desktop, session, new( new( 120, 90 ) ),
            new( 10, 10, 100, 80 ), id => id == pictureId ? picturePng : null, UiText.English.Capture, TestContext.Current.CancellationToken );

        using var image = SKBitmap.Decode( bundle.Image );
        using var clean = SKBitmap.Decode( Path.Combine( bundle.Bundle, "image-clean.png" ) );

        Assert.Equal( SKColors.Lime, image.GetPixel( 30, 20 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 0, 0 ) );
        Assert.Equal( SKColors.Blue, clean.GetPixel( 30, 20 ) );
    }

    [Fact]
    public void EmptyLiveBundleWritesIdenticalMarkedAndCleanCropPngs( )
    {
        var desktop = FakeDesktopCapture.Solid( 100, 80, 10, 140, 220 );

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Anything here?", desktop, Session.Create( ), new( new( 100, 80 ) ),
            new( 10, 10, 70, 60 ), _ => null, UiText.English.Capture, TestContext.Current.CancellationToken );

        var imageBytes = File.ReadAllBytes( bundle.Image );
        var cleanBytes = File.ReadAllBytes( Path.Combine( bundle.Bundle, "image-clean.png" ) );

        Assert.Equal( 0, bundle.MarkCount );
        Assert.Equal( imageBytes, cleanBytes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PngBackedMarkedBundlePaintsBadgesOnMutableBitmap( bool cropped )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 140, 255, 0, 0 );
        var original = Sample( );
        var box = Assert.IsType<RectangleShape>( original.Document.Active.Shapes[0] ) with { Placement = new( new( 50, 40 ), 0 ) };
        var scene = original.Document.Active with { Shapes = [box] };
        var snapshot = original with { Document = original.Document with { Scenes = [scene] } };
        var zoomed = new Viewport( new( 200, 140 ) ) { Zoom = 2 };
        Rect2? region = cropped ? new( 10, 10, 190, 130 ) : null;

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, snapshot, zoomed, region,
            _ => null, UiText.English.Capture, TestContext.Current.CancellationToken );

        using var image = SKBitmap.Decode( bundle.Image );

        Assert.Equal( 1, bundle.MarkCount );
        Assert.Equal( cropped ? 180 : 200, image.Width );
        Assert.Equal( cropped ? 120 : 140, image.Height );
        Assert.True( FirstMarkedRow( image ) < image.Height );
    }

    [Fact]
    public void PaintBadgesRefusesImmutableBitmap( )
    {
        var png = ScenePngBuilder.Image( 60, 40, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        using var readOnly = ExportPixels.Decode( png );
        var mark = new CaptureBundleMark( 1, "rectangle", new( 0.1f, 0.1f, 0.5f, 0.5f ), new( 10, 10, 30, 25 ), "#ff0000", null, null, null, null, null );

        Assert.Throws<InvalidOperationException>( ( ) =>
            CaptureBundleMarks.PaintBadges( readOnly, [mark], 1, TestContext.Current.CancellationToken ) );
    }

    private static int FirstMarkedRow( SKBitmap image )
    {
        for ( var y = 0; y < image.Height; y++ )
        {
            for ( var x = 0; x < image.Width; x++ )
            {
                if ( image.GetPixel( x, y ) != SKColors.Blue )
                {
                    return y;
                }
            }
        }

        throw new InvalidOperationException( "The image has no marks." );
    }

    private static int FirstInkInRun( SKBitmap image, int column, int row )
    {
        Assert.Equal( SKColors.Red, image.GetPixel( column, row ) );

        while ( row > 0 && image.GetPixel( column, row - 1 ) == SKColors.Red )
        {
            row--;
        }

        return row;
    }

    private static void AssertTwoCompactBadgesAcross( SKBitmap image, int row )
    {
        Assert.Contains( Enumerable.Range( 0, 10 ), x => image.GetPixel( x, row ).Green > 0 );
        Assert.Contains( Enumerable.Range( 15, 10 ), x => image.GetPixel( x, row ).Green > 0 );
    }
}
