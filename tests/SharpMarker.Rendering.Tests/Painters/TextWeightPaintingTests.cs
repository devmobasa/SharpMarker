using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "Linux" )]
public sealed class TextWeightPaintingTests
{
    private const int PanelWidth = 800;

    private const int PanelHeight = 600;

    [Theory]
    [InlineData( false, 1 )]
    [InlineData( false, 2 )]
    [InlineData( true, 1 )]
    [InlineData( true, 2 )]
    public void WeightStepHasStablePixelsInBothLanguagesAndScales( bool chinese, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ChineseChromeFixture.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { Visible = false } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( PanelWidth, PanelHeight ), uiText: ui );
        app.Execute( PaletteCommandNames.TextWeight );
        var nodes = app.Build( );
        var rows = nodes.Select( node => node.Payload ).OfType<WidgetVisual>( ).Where( row => row.Decoration is TextWeightVisual ).ToArray( );
        Assert.Equal( [400, 700], rows.Select( row => (( TextWeightVisual ) row.Decoration!).Weight ) );
        Assert.Equal( "400", Assert.Single( rows, row => row.Checked == true ).Detail );
        using var composer = FrameComposer.ForController( app, _ => null, stop: TestContext.Current.CancellationToken );
        using var bitmap = new SKBitmap( PanelWidth * scale, PanelHeight * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        var name = $"text-weight-{ui.Language}-{scale}.png";
        SaveRender( name, bitmap );
        GoldenTests.Compare( name, bitmap );
    }

    [Theory]
    [InlineData( "bold", 700, false, false )]
    [InlineData( "italic", 400, true, false )]
    [InlineData( "halo", 400, false, true )]
    public void BoldItalicAndHaloHaveStableDistinctPixels( string name, int weight, bool italic, bool halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var bitmap = new SKBitmap( 500, 150, SKColorType.Rgba8888, SKAlphaType.Premul );
        var shape = Sample( "Sans", weight, italic, halo );
        var viewport = new Viewport( new( 500, 150 ) );
        composer.Render( bitmap, ComposerTests.Frame( [shape with { TextStyle = new( "Sans", 32 ) }] ), viewport );
        var regular = bitmap.Bytes;
        composer.Render( bitmap, ComposerTests.Frame( [shape] ), viewport, forceFull: true );

        Assert.NotEqual( regular, bitmap.Bytes );
        var file = $"text-format-{name}.png";
        SaveRender( file, bitmap );
        GoldenTests.Compare( file, bitmap );
    }

    [Fact]
    public void RealResolvedFacesHideDuplicateWeightsAndMarkTheFaceOfTheCurrentWeight( )
    {
        using var text = new SkiaTextLayoutEngine( );
        var style = new TextStyle( "DejaVu Serif", 24, 600 );
        var weights = text.DistinctTextWeights( style, out var current );
        Assert.Equal( 700, current );

        Assert.Contains( 400, weights );
        Assert.Contains( 700, weights );
        Assert.True( weights.Length < 6 );
        var faces = new HashSet<nint>( );
        foreach ( var weight in weights )
        {
            using var fontStyle = new SKFontStyle( weight, 5, SKFontStyleSlant.Upright );
            using var face = SKTypeface.FromFamilyName( style.Family, fontStyle );
            Assert.True( faces.Add( face.Handle ), "Every offered weight must resolve to a different native face." );
        }

        Assert.DoesNotContain( 500, weights );
        Assert.DoesNotContain( 600, weights );
        Assert.DoesNotContain( 900, weights );
        var config = new AppConfig { Drawing = new( ) { FontFamily = "DejaVu Serif", FontWeight = 600 } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( PanelWidth, PanelHeight ) );
        app.Execute( PaletteCommandNames.TextWeight );
        var chosen = Assert.Single( app.Build( ), node => node.Payload is WidgetVisual { Decoration: TextWeightVisual, Checked: true } );
        Assert.Equal( "700", Assert.IsType<WidgetVisual>( chosen.Payload ).Detail );
    }

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void RealFontProofsRenderEveryWeightAndBothPaletteLanguagesAtBothScales( )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text );
        var hashes = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var weight in new[] { 300, 400, 500, 600, 700, 900 } )
        {
            using var bitmap = new SKBitmap( 500, 150, SKColorType.Rgba8888, SKAlphaType.Premul );
            composer.Render( bitmap, ComposerTests.Frame( [Sample( "Noto Serif CJK SC", weight )] ), new( new( 500, 150 ) ), forceFull: true );
            SaveRender( $"text-weight-{weight}.png", bitmap );
            hashes.Add( Convert.ToHexString( System.Security.Cryptography.SHA256.HashData( bitmap.Bytes ) ) );
        }

        Assert.Equal( 6, hashes.Count );
        foreach ( var chinese in new[] { false, true } )
        {
            foreach ( var scale in new[] { 1, 2 } )
            {
                RealPalette( text, chinese, scale );
            }
        }
    }

    private static void RealPalette( SkiaTextLayoutEngine text, bool chinese, int scale )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = new AppConfig
        {
            Drawing = new( ) { FontFamily = "Noto Serif CJK SC" },
            Overlay = new( ) { AnimatePalette = false },
            Toolbar = new( ) { Visible = false }
        };

        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( PanelWidth, PanelHeight ), uiText: ui );
        app.Execute( PaletteCommandNames.TextWeight );
        var frame = app.Build( );
        Assert.Equal( 6, frame.Count( node => node.Payload is WidgetVisual { Decoration: TextWeightVisual } ) );
        using var composer = FrameComposer.ForController( app, _ => null, stop: TestContext.Current.CancellationToken );
        using var bitmap = new SKBitmap( PanelWidth * scale, PanelHeight * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, frame, app.State.Viewport, scale );
        SaveRender( $"palette-real-{ui.Language}-{scale}.png", bitmap );
    }

    private static TextShape Sample( string family, int weight, bool italic = false, bool halo = false ) => new( )
    {
        Id = new( Guid.Parse( "1f0a6245-b6d1-4a5a-a151-6283cce1bcd5" ) ),
        Placement = new( new( 30, 50 ), 0 ),
        Style = new( halo ? new Rgba( 255, 255, 255 ) : new Rgba( 200, 40, 80 ), 2, null, 1, LineCap.Round, LineJoin.Round ),
        Text = "Photo annotation 0123",
        TextStyle = new( family, 32, weight, italic, Halo: halo )
    };

    private static void SaveRender( string name, SKBitmap bitmap )
    {
        Directory.CreateDirectory( TextWeightRenderNames.Directory );
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        using var output = File.Create( Path.Combine( TextWeightRenderNames.Directory, name ) );
        encoded.SaveTo( output );
    }
}

internal static class TextWeightRenderNames
{
    internal const string Directory = "/tmp/text-weight";
}
