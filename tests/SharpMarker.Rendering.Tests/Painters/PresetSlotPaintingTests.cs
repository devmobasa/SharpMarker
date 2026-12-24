using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PresetSlotPaintingTests
{
    private const int OutputWidth = 1920;

    private const int OutputHeight = 300;

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void MatchingSlotsPaintTheActiveToolPlateAndChangingSettingsRemovesIt( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( OutputWidth, OutputHeight ) );
        s.Command( PresetSlotCommands.Save( 2 ) );
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:slot:2" ).Bounds;

        var checkedPlate = new SKColor( 20, 51, 91 );
        using var lit = Render( composer, s, scale );
        Assert.True( CountColor( lit, bounds, scale, checkedPlate ) > 0 );

        s.Command( CommandNames.SetColorBlue );
        using var dark = Render( composer, s, scale );
        Assert.Equal( 0, CountColor( dark, bounds, scale, checkedPlate ) );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void SavedSlotsPaintTheirSwatchAndIconWhileEmptySlotsHaveOnlyTheirNumber( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( OutputWidth, OutputHeight ) );
        s.Command( PresetSlotCommands.Save( 1 ) );

        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:slot:2" ).Bounds;

        using var empty = Render( composer, s, scale );
        s.Command( CommandNames.SetColorBlue );
        s.Command( PresetSlotCommands.Save( 2 ) );
        using var saved = Render( composer, s, scale );

        var blue = new SKColor( 64, 156, 255 );
        Assert.Equal( 0, CountColor( empty, bounds, scale, blue ) );
        Assert.True( CountColor( saved, bounds, scale, blue ) > 0 );
        var ink = new SKColor( 239, 240, 242 );
        Assert.True( CountColor( saved, bounds, scale, ink ) > CountColor( empty, bounds, scale, ink ) );

        if ( scale == 1 && Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            Save( empty, Path.Combine( folder, "preset-slots-empty.png" ) );
            Save( saved, Path.Combine( folder, "preset-slots-saved.png" ) );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheSaveButtonIsFlatLikeItsNeighboursUntilItIsHovered( bool chinese )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( OutputWidth, OutputHeight ),
            uiText: chinese ? UiText.SimplifiedChinese : UiText.English );
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:save-style" ).Bounds;

        using var resting = Render( composer, s, 2 );
        s.Move( bounds.Center.X, bounds.Center.Y );
        using var hovered = Render( composer, s, 2 );

        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { } folder )
        {
            Directory.CreateDirectory( folder );
            Save( resting, Path.Combine( folder, $"save-style-{chinese}-resting.png" ) );
            Save( hovered, Path.Combine( folder, $"save-style-{chinese}-hovered.png" ) );
        }

        // The panel shows above every plate; the probe is just inside the hover plate, left of the icon.
        var panel = resting.GetPixel( ( int ) (bounds.Center.X * 2), ( int ) ((bounds.Top + 2) * 2) );
        var x = ( int ) ((bounds.Left + 6) * 2);
        var y = ( int ) (bounds.Center.Y * 2);
        Assert.Equal( panel, resting.GetPixel( x, y ) );
        Assert.NotEqual( panel, hovered.GetPixel( x, y ) );
    }

    private static SKBitmap Render( FrameComposer composer, Scenario s, float scale )
    {
        var bitmap = new SKBitmap( ( int ) MathF.Round( OutputWidth * scale ), ( int ) MathF.Round( OutputHeight * scale ),
            SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( bitmap, s.App.Build( ), s.App.State.Viewport, scale );

        return bitmap;
    }

    private static int CountColor( SKBitmap bitmap, Rect2 bounds, float scale, SKColor color )
    {
        var count = 0;
        for ( var y = ( int ) MathF.Ceiling( bounds.Top * scale ); y < ( int ) (bounds.Bottom * scale); y++ )
        {
            for ( var x = ( int ) MathF.Ceiling( bounds.Left * scale ); x < ( int ) (bounds.Right * scale); x++ )
            {
                if ( bitmap.GetPixel( x, y ) == color )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static void Save( SKBitmap bitmap, string path )
    {
        using var png = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( path, png.ToArray( ) );
    }
}
