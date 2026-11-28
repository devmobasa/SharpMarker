using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The review of a canvas export shows a bounded preview of its PNG. However the preview is built, it is the preview that decoding the
/// exported PNG gives, and the PNG is the one the renderer encodes on its own. A direct export, which nobody reviews, delivers that same PNG
/// and makes no preview.
/// </summary>
public sealed class ExportReviewPreviewTests
{
    public static TheoryData<ExportPreviewCase> Cases => new( Enum.GetValues<ExportPreviewCase>( ) );

    [Theory]
    [MemberData( nameof( Cases ) )]
    public async Task TheReviewPreviewIsThePreviewOfTheDecodedPng( ExportPreviewCase which )
    {
        var export = ExportPreviewScenes.For( which );

        var prepared = await export.PrepareAsync( TestContext.Current.CancellationToken );
        var decoded = ExportPixels.Prepare( prepared.Png.ToArray( ), prepared.Caption );

        Assert.Equal( (decoded.Width, decoded.Height), (prepared.Width, prepared.Height) );
        if ( !Same( decoded.Preview, prepared.Preview ) )
        {
            Assert.Fail( Difference( decoded.Preview, prepared.Preview ) );
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public async Task TheReviewKeepsThePngTheRendererEncodes( ExportPreviewCase which )
    {
        var export = ExportPreviewScenes.For( which );

        var prepared = await export.PrepareAsync( TestContext.Current.CancellationToken );
        var png = export.Png( );

        Assert.Equal( (export.Width, export.Height), (prepared.Width, prepared.Height) );
        if ( !Same( png, prepared.Png ) )
        {
            Assert.Fail( $"The review's PNG has {prepared.Png.Length} bytes, the renderer's {png.Length}; " + Difference( png, prepared.Png ) );
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public async Task ADirectExportDeliversThePngTheRendererEncodesWithNoPreview( ExportPreviewCase which )
    {
        var export = ExportPreviewScenes.For( which );

        var prepared = await export.PrepareAsync( TestContext.Current.CancellationToken, preview: false );
        var png = export.Png( );

        Assert.Equal( (export.Width, export.Height), (prepared.Width, prepared.Height) );
        Assert.True( prepared.Preview.IsEmpty );
        if ( !Same( png, prepared.Png ) )
        {
            Assert.Fail( $"The direct export's PNG has {prepared.Png.Length} bytes, the renderer's {png.Length}; " + Difference( png, prepared.Png ) );
        }
    }

    private static bool Same( ReadOnlyMemory<byte> expected, ReadOnlyMemory<byte> actual ) => expected.Span.SequenceEqual( actual.Span );

    /// <summary>How two images differ, pixel by pixel, for a failure message.</summary>
    private static string Difference( ReadOnlyMemory<byte> expected, ReadOnlyMemory<byte> actual )
    {
        using var left = SKBitmap.Decode( expected.Span );
        using var right = SKBitmap.Decode( actual.Span );
        if ( left.Width != right.Width || left.Height != right.Height )
        {
            return $"the images are {left.Width}x{left.Height} and {right.Width}x{right.Height}.";
        }

        var differing = 0;
        var largest = 0;
        var first = "none";
        for ( var y = 0; y < left.Height; y++ )
        {
            for ( var x = 0; x < left.Width; x++ )
            {
                var delta = Delta( left.GetPixel( x, y ), right.GetPixel( x, y ) );
                if ( delta == 0 )
                {
                    continue;
                }

                if ( differing == 0 )
                {
                    first = $"({x}, {y}) {left.GetPixel( x, y )} against {right.GetPixel( x, y )}";
                }

                differing++;
                largest = Math.Max( largest, delta );
            }
        }

        return $"{differing} pixels differ, by up to {largest} in a channel; the first at {first}.";
    }

    private static int Delta( SKColor left, SKColor right )
    {
        var red = Math.Abs( left.Red - right.Red );
        var green = Math.Abs( left.Green - right.Green );
        var blue = Math.Abs( left.Blue - right.Blue );
        var alpha = Math.Abs( left.Alpha - right.Alpha );

        return Math.Max( Math.Max( red, green ), Math.Max( blue, alpha ) );
    }
}
