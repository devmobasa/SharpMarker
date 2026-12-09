using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

public sealed class InlineDrawingPreviewTests
{
    private const double MinimumMatchingInkFraction = 0.95;

    [Theory]
    [InlineData( Tool.Pen )]
    [InlineData( Tool.Text )]
    public void BothBoardsShowTheCompleteInlineSample( Tool tool )
    {
        var draft = new AppConfig { Drawing = new DrawingConfig { DefaultColor = "red", FontSize = 36 } };
        using var painter = new StylePreviewRenderer( );

        var sample = painter.RenderDrawingSample( draft, tool, 440, 84, 1, new EnglishStylePreviewText( ) );
        var (left, right, matched) = MatchingInk( sample, DrawingColors.Named( "red" ) );

        Assert.True( left > 0 );
        Assert.True( right > 0 );
        Assert.True( matched >= Math.Max( left, right ) * MinimumMatchingInkFraction, $"Matched {matched} of {left} and {right} ink pixels." );
    }

    [Theory]
    [InlineData( Tool.Pen )]
    [InlineData( Tool.Text )]
    public void TheInlineSampleFollowsTheStartingCanvasProfile( Tool tool )
    {
        var red = DrawingColors.Named( "red" );
        var blue = new Rgba( 20, 90, 220 );
        var profile = new RenderProfileConfig { Id = "ocean", Mappings = [new( ) { From = red.ToHex( ), To = blue.ToHex( ) }] };
        var draft = new AppConfig
        {
            Drawing = new DrawingConfig { DefaultColor = "red", FontSize = 48 },
            RenderProfiles = new RenderProfilesConfig { Active = profile.Id, Profiles = [profile] }
        };
        var uiOnly = draft with { RenderProfiles = draft.RenderProfiles with { ApplyToCanvas = false, ApplyToUi = true } };
        using var painter = new StylePreviewRenderer( );
        var text = new EnglishStylePreviewText( );

        var mapped = painter.RenderDrawingSample( draft, tool, 440, 84, 2, text );
        var asDrawn = painter.RenderDrawingSample( uiOnly, tool, 440, 84, 2, text );

        Assert.True( HasPixel( mapped, blue ) );
        Assert.False( HasPixel( mapped, red ) );
        Assert.True( HasPixel( asDrawn, red ) );
        Assert.False( HasPixel( asDrawn, blue ) );
    }

    [Theory]
    [InlineData( StrokeHalo.Off, "#FEFEFE" )]
    [InlineData( StrokeHalo.On, "#F8F9FC" )]
    public void TheDrawingPreviewRendersAndJudgesTheMappedInk( StrokeHalo halo, string target )
    {
        var red = DrawingColors.Named( "red" );
        Assert.True( Rgba.TryParseHex( target, out var pale ) );
        var profile = new RenderProfileConfig { Id = "pale", Mappings = [new( ) { From = red.ToHex( ), To = target }] };
        var draft = new AppConfig
        {
            Drawing = new DrawingConfig { DefaultColor = "red", StrokeHalo = halo },
            RenderProfiles = new RenderProfilesConfig { Active = profile.Id, Profiles = [profile] }
        };
        var uiOnly = draft with { RenderProfiles = draft.RenderProfiles with { ApplyToCanvas = false, ApplyToUi = true } };
        using var painter = new StylePreviewRenderer( );
        var text = new EnglishStylePreviewText( );

        var mapped = painter.Render( draft, StylePreviewBoard.Whiteboard, 400, 176, 2, text );
        var asDrawn = painter.Render( uiOnly, StylePreviewBoard.Whiteboard, 400, 176, 2, text );

        Assert.True( HasPixel( mapped.Pixels, pale ) );
        Assert.False( HasPixel( mapped.Pixels, red ) );
        Assert.True( mapped.HardToSee );
        Assert.Contains( pale.ToHex( ), mapped.Description );
        Assert.True( HasPixel( asDrawn.Pixels, red ) );
        Assert.False( asDrawn.HardToSee );
    }

    [Theory]
    [InlineData( "thickness" )]
    [InlineData( "halo" )]
    [InlineData( "colour" )]
    [InlineData( "smoothing" )]
    [InlineData( "text size" )]
    public void TheInlineSampleDrawsTheDraftChange( string change )
    {
        var baseline = new DrawingConfig { DefaultColor = "black", SmoothingPasses = 0 };
        var edited = change switch
        {
            "thickness" => baseline with { DefaultThickness = 16 },
            "halo" => baseline with { StrokeHalo = StrokeHalo.On },
            "colour" => baseline with { DefaultColor = "blue" },
            "smoothing" => baseline with { SmoothingPasses = 6 },
            _ => baseline with { FontSize = 48 }
        };
        var tool = change == "text size" ? Tool.Text : Tool.Pen;
        using var painter = new StylePreviewRenderer( );
        var text = new EnglishStylePreviewText( );

        var before = painter.RenderDrawingSample( new( ) { Drawing = baseline }, tool, 440, 84, 1, text );
        var after = painter.RenderDrawingSample( new( ) { Drawing = edited }, tool, 440, 84, 1, text );

        Assert.NotEqual( before.Bgra.ToArray( ), after.Bgra.ToArray( ) );
    }

    private static bool HasPixel( RasterPixels raster, Rgba color )
    {
        ReadOnlySpan<byte> pixel = [color.B, color.G, color.R, color.A];
        var bytes = raster.Bgra.Span;
        for ( var offset = 0; offset < bytes.Length; offset += pixel.Length )
        {
            if ( bytes.Slice( offset, pixel.Length ).SequenceEqual( pixel ) )
            {
                return true;
            }
        }

        return false;
    }

    private static (int Left, int Right, int Matched) MatchingInk( RasterPixels raster, Rgba color )
    {
        ReadOnlySpan<byte> pixel = [color.B, color.G, color.R, color.A];
        var bytes = raster.Bgra.Span;
        var stride = raster.Width * pixel.Length;
        var half = raster.Width / 2 * pixel.Length;
        var left = 0;
        var right = 0;
        var matched = 0;
        for ( var row = 0; row < bytes.Length; row += stride )
        {
            for ( var column = 0; column < half; column += pixel.Length )
            {
                var onWhite = bytes.Slice( row + column, pixel.Length ).SequenceEqual( pixel );
                var onBlack = bytes.Slice( row + half + column, pixel.Length ).SequenceEqual( pixel );
                left += onWhite ? 1 : 0;
                right += onBlack ? 1 : 0;
                matched += onWhite && onBlack ? 1 : 0;
            }
        }

        return (left, right, matched);
    }
}
