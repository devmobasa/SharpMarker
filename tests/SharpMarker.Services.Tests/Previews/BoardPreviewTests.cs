using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

/// <summary>Board samples at the pixel boundary: 100% paper spacing, background and the board's actual starting ink.</summary>
public sealed class BoardPreviewTests
{
    private const int Width = 240;

    private const int Height = 120;

    private const int BytesPerPixel = 4;

    [Theory]
    [InlineData( "notes-", "#203040", 32, 48, 64 )]
    [InlineData( "notes", "#invalid", 255, 255, 255 )]
    public void AnUnusableDraftShowsPlainPaperInItsParsedColourOrWhite( string id, string color, byte red, byte green, byte blue )
    {
        using var renderer = new StylePreviewRenderer( );
        var template = new BoardTemplateConfig { Id = id, Name = "Notes", Color = color, Paper = "grid" };
        var draft = new AppConfig { Boards = new( ) { Templates = [template] } };
        var expected = new Rgba( red, green, blue );
        var missing = renderer.RenderBoard( id, new( ), Width, Height, 1 );

        Assert.Equal( Width * Height, Count( missing, 0, 0, Width, Height, new( 255, 255, 255 ) ) );

        var pixels = renderer.RenderBoard( template, draft, Width, Height, 1 );

        Assert.Equal( Width * Height, Count( pixels, 0, 0, Width, Height, expected ) );
        Assert.Equal( pixels.Bgra.ToArray( ), renderer.RenderBoard( id, draft, Width, Height, 1 ).Bgra.ToArray( ) );
    }

    [Theory]
    [InlineData( "plain", 24, 24, false )]
    [InlineData( "grid", 24, 12, true )]
    [InlineData( "dots", 24, 24, true )]
    [InlineData( "lines", 12, 24, true )]
    [InlineData( "isometric-lines", 10, 30, true )]
    [InlineData( "isometric-dots", 21, 12, true )]
    public void PaperMarksAppearAtTheirWorldSpacing( string paper, int x, int y, bool mark )
    {
        using var renderer = new StylePreviewRenderer( );
        var template = new BoardTemplateConfig { Id = "sample", Name = "Sample", Color = "#ffffff", Paper = paper, Spacing = 24 };
        var pixels = renderer.RenderBoard( template, new( ), Width, Height, 1 );

        Assert.Equal( new Rgba( 255, 255, 255 ), Pixel( pixels, 7, 5 ) );
        Assert.Equal( mark, Pixel( pixels, x, y ).R < 250 );
        if ( mark )
        {
            var spaced = renderer.RenderBoard( template with { Spacing = 48 }, new( ), Width, Height, 1 );

            Assert.Equal( new Rgba( 255, 255, 255 ), Pixel( spaced, x, y ) );
        }
    }

    [Theory]
    [InlineData( "whiteboard", 0, 0, 0 )]
    [InlineData( "blackboard", 255, 255, 255 )]
    public void AShippedBoardStartsWithContrastingStrokeAndText( string id, byte red, byte green, byte blue )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig { Drawing = new( ) { StrokeHalo = StrokeHalo.Off } };
        var pixels = renderer.RenderBoard( id, draft, Width, Height, 1 );
        var ink = new Rgba( red, green, blue );

        Assert.True( Count( pixels, 20, 40, 140, 90, ink ) > 30 );
        Assert.True( Count( pixels, 155, 30, 235, 90, ink ) > 15 );
    }

    [Fact]
    public void AShippedOverrideUsesItsColourPaperAndOwnPenInBothEntryPoints( )
    {
        using var renderer = new StylePreviewRenderer( );
        var template = new BoardTemplateConfig
        {
            Id = "whiteboard",
            Name = "Blue notes",
            Color = "#203040",
            Paper = "grid",
            Spacing = 24,
            PenColor = "#ff8000"
        };

        var draft = new AppConfig { Boards = new( ) { Templates = [template] }, Drawing = new( ) { StrokeHalo = StrokeHalo.Off } };
        var pixels = renderer.RenderBoard( "whiteboard", draft, Width, Height, 1 );

        Assert.Equal( new Rgba( 32, 48, 64 ), Pixel( pixels, 7, 5 ) );
        Assert.NotEqual( Pixel( pixels, 7, 5 ), Pixel( pixels, 24, 12 ) );
        Assert.True( Count( pixels, 20, 40, 140, 90, new( 255, 128, 0 ) ) > 30 );
        Assert.True( Count( pixels, 155, 30, 235, 90, new( 255, 128, 0 ) ) > 15 );
        Assert.Equal( pixels.Bgra.ToArray( ), renderer.RenderBoard( template, draft, Width, Height, 1 ).Bgra.ToArray( ) );
    }

    [Theory]
    [InlineData( 1.25, 300, 150 )]
    [InlineData( 2, 480, 240 )]
    public void DisplayScalingKeepsPaperAtOneHundredPercentZoom( double scale, int width, int height )
    {
        using var renderer = new StylePreviewRenderer( );
        var template = new BoardTemplateConfig { Id = "sample", Name = "Sample", Color = "#ffffff", Paper = "dots", Spacing = 24 };
        var pixels = renderer.RenderBoard( template, new( ), Width, Height, scale );

        Assert.Equal( (width, height), (pixels.Width, pixels.Height) );
        Assert.True( Pixel( pixels, ( int ) (24 * scale), ( int ) (24 * scale) ).R < 250 );
        Assert.Equal( new Rgba( 255, 255, 255 ), Pixel( pixels, ( int ) (12 * scale), ( int ) (12 * scale) ) );
    }

    private static int Count( RasterPixels pixels, int left, int top, int right, int bottom, Rgba ink )
    {
        var count = 0;
        for ( var y = top; y < bottom; y++ )
        {
            for ( var x = left; x < right; x++ )
            {
                if ( Pixel( pixels, x, y ) == ink )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Rgba Pixel( RasterPixels pixels, int x, int y )
    {
        var offset = (y * pixels.Width + x) * BytesPerPixel;
        var bytes = pixels.Bgra.Span;

        return new( bytes[offset + 2], bytes[offset + 1], bytes[offset], bytes[offset + 3] );
    }
}
