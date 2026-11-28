using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Text halos that read the background count only ground that is opaque and known; anything the desktop or nothing could show through
/// leaves the halo of the text's own colour. They decode nothing a PDF's budget has not admitted.
/// </summary>
public sealed class TextHaloGroundTests
{
    private static readonly Rgba Yellow = new( 255, 230, 40 );

    private static readonly AssetId Clear = new( new string( 'c', 64 ) );

    private static readonly AssetId Desktop = new( new string( 'f', 64 ) );

    private static InkColors Background => InkColors.AsDrawn.WithTextHalo( TextHaloColor.Background );

    private static TextShape Label( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 40, 100 ), 0 ),
        Text = "Halo",
        TextStyle = new( "Sans", 40 ) { Halo = true },
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Text ) with
        {
            Stroke = Yellow
        }
    };

    /// <summary>
    /// A fully transparent picture over a transparent underlay looks just like the live desktop, so the text keeps its own colour's black
    /// halo there too, instead of reading the transparent pixels as black.
    /// </summary>
    [Fact]
    public void ATransparentPicturePageGivesTheHaloOfTheLiveDesktop( )
    {
        var transparent = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Transparent );
        var picture = new ImageBackground( Clear, ImageFit.Stretch ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 0, 0, 0, 0 ) };

        using var page = Paint( ComposerTests.Frame( [Label( )], background: picture ), _ => transparent );
        using var live = Paint( ComposerTests.Frame( [Label( )], backdrop: Backdrop.Live ), _ => null );

        Assert.Equal( 0, Whitish( live ) );
        Assert.Equal( 0, Whitish( page ) );
    }

    /// <summary>An opaque picture is known ground: yellow text over a black picture takes a white halo.</summary>
    [Fact]
    public void AnOpaquePicturePageIsReadAsGround( )
    {
        var black = ScenePngBuilder.Image( 400, 300, PngColor.Rgb, ( _, _ ) => SKColors.Black );
        var picture = new ImageBackground( Clear, ImageFit.Stretch ) { Frame = new( 0, 0, 400, 300 ), Underlay = new( 0, 0, 0, 0 ) };

        using var page = Paint( ComposerTests.Frame( [Label( )], background: picture ), _ => black );

        Assert.True( Whitish( page ) > 40, "A white halo round yellow text over a black picture" );
    }

    /// <summary>
    /// A live page drawn as a picture for its redaction sizes its rasters after the frozen desktop its text halos read, so a 400 × 300
    /// export under a 2 MiB budget draws its picture smaller instead of failing to decode the desktop afterwards.
    /// </summary>
    [Fact]
    public void APdfPictureCountsTheHaloDesktopBeforeSizingItsRasters( )
    {
        var desktop = ScenePngBuilder.Image( 400, 300, PngColor.Rgb, ( _, _ ) => SKColors.Black );
        var view = new Viewport( new( 400, 300 ) ) { Frozen = new( Desktop, true ) };
        var cover = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 200 ), 0 ),
            Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Pen ),
            Area = new( RedactionAreaKind.Rectangle, new( 40, 30 ) ),
            Mode = RedactionMode.Blur,
            Strength = 12
        };

        var scene = Scene.Create( "Live" ) with { Shapes = [Label( ), cover] };

        var pdf = DocumentPdf.Render( [new( scene, Backdrop.Live, view )], "Budget", 1, id => id == Desktop ? desktop : null, _ => null,
            DateTimeOffset.UnixEpoch, ComposerTests.Font( ), TestContext.Current.CancellationToken, 2L * 1024 * 1024, Background.OverScreen( view ) );

        Assert.StartsWith( "%PDF-", System.Text.Encoding.Latin1.GetString( pdf ) );
    }

    private static SKBitmap Paint( ImmutableArray<DisplayNode> frame, Func<AssetId, ReadOnlyMemory<byte>?> assets )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, assets, colors: ( ) => Background );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        return pixels;
    }

    /// <summary>Drawn pixels near white: a white halo, never yellow ink, which has little blue.</summary>
    private static int Whitish( SKBitmap pixels )
    {
        var count = 0;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                var color = pixels.GetPixel( x, y );
                if ( color.Alpha > 100 && Math.Min( color.Red, color.Blue ) > 150 )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
