using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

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
