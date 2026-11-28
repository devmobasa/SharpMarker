using System.Text.Json.Nodes;
using SharpMarker.Proofs.Validation;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class LiveGeometryTests
{
    [Fact]
    public void ASparseBlankEnteringStripCannotHideInTheWholeFrameAverage( )
    {
        using var sharp = Solid( 1280, 720 );
        sharp.SetPixel( 1275, 200, SKColors.Black );
        using var blank = Solid( 1280, 720 );

        var error = Assert.Throws<ProofFailure>( ( ) => LiveGeometry.CheckTransientPan( blank, sharp, -40, -30 ) );

        Assert.Contains( "Entering strip", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void AHeldFrameThatMatchesTheSettledOneReportsItsErrors( )
    {
        using var sharp = Solid( 1280, 720 );
        using var held = Solid( 1280, 720 );

        var errors = LiveGeometry.CheckTransientPan( held, sharp, -40, -30 );

        Assert.Equal( 0, errors["mean_rgba_error"]!.GetValue<double>( ) );
        Assert.Equal( [0, 0], errors["entering_strip_max_channel_error"]!
            .AsArray( )
            .Select( maximum => maximum!.GetValue<int>( ) ) );
    }

    [Theory]
    [InlineData( 481, 112 )]
    [InlineData( 480, 100 )]
    public void ResizeRejectsAnAnchorShiftOrAWrongAspectSize( double x, double height )
    {
        var before = Document( "old", 480, 100, 80 );

        Assert.Throws<ProofFailure>( ( ) => LiveGeometry.CheckStrokeResize( before, Document( "new", x, 140, height ), "stroke", 140, 112 ) );
    }

    [Fact]
    public void ResizeAcceptsTheSameAnchorAtTheExpectedSize( )
    {
        var before = Document( "old", 480, 100, 80 );

        LiveGeometry.CheckStrokeResize( before, Document( "new", 480, 140, 112 ), "stroke", 140, 112 );
    }

    private static JsonObject Document( string geometry, double x, double width, double height ) => new( )
    {
        ["document"] = new JsonObject
        {
            // Shown on a board, after the live desktop's empty page, as a session started with --mode whiteboard is.
            ["activeScene"] = "board",
            ["scenes"] = new JsonArray( new JsonObject { ["id"] = "overlay", ["shapes"] = new JsonArray( ) },
                new JsonObject
                {
                    ["id"] = "board",
                    ["shapes"] = new JsonArray( new JsonObject
                    {
                        ["id"] = "stroke",
                        ["placement"] = new JsonObject { ["x"] = x, ["y"] = 250 },
                        ["geometry"] = geometry
                    } )
                } )
        },
        ["geometryPool"] = new JsonObject { [geometry] = new JsonObject { ["points"] = new JsonArray( 0, 0, width, height ) } }
    };

    private static SKBitmap Solid( int width, int height )
    {
        var image = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        image.Erase( SKColors.White );

        return image;
    }
}
