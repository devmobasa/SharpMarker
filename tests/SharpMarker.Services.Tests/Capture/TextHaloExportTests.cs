using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>
/// With <c>drawing.textHaloColor</c> = Background, every picture made of what the screen shows gives a text the halo the screen gives it:
/// yellow text takes a white halo on a black board or over a frozen black desktop, and the black halo of its own colour over the live
/// desktop, whatever the picture is painted over: no board, no desktop, or a fresh capture of the desktop.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class TextHaloExportTests
{
    private const int Width = 200;

    private const int Height = 120;

    private static readonly Rgba Yellow = new( 255, 230, 40 );

    private static readonly AssetId Desktop = new( new string( 'f', 64 ) );

    private static readonly byte[] BlackDesktop = ScenePngBuilder.Image( Width, Height, PngColor.Rgb, ( _, _ ) => SKColors.Black );

    private static readonly ExportPlan Native = new( Width, Height, 1, null, null );

    /// <summary>The screen over the live desktop, whose pixels the overlay does not know.</summary>
    private static readonly Viewport Live = new( new( Width, Height ) );

    /// <summary>The screen over a frozen black desktop.</summary>
    private static readonly Viewport Frozen = Live with { Frozen = new( Desktop, true ) };

    private static InkColors Shown => InkColors.AsDrawn.WithTextHalo( TextHaloColor.Background );

    private static TextShape Label( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 30, 40 ), 0 ),
        Text = "Halo",
        TextStyle = new( "Sans", 40 ) { Halo = true },
        Style = Session
                .Create( )
                .Tools.StyleFor( Tool.Text ) with
        {
            Stroke = Yellow
        }
    };

    /// <summary>A session whose shown page has <paramref name="background"/> and the label.</summary>
    private static Session Page( Background background )
    {
        var session = Session.Create( );
        var active = session.Document.ActiveScene;
        var scenes = session.Document.Scenes.Select( scene => scene.Id == active ? scene with { Background = background, Shapes = [Label( )] } : scene );

        return session with { Document = session.Document with { Scenes = [.. scenes] } };
    }

    private static Session BlackBoard( ) => Page( new BoardBackground( new( 0, 0, 0 ) ) );

    private static Session LivePage( ) => Page( new InheritBackground( ) );

    private static ReadOnlyMemory<byte>? Assets( AssetId id ) => id == Desktop ? BlackDesktop : null;

    /// <summary>The page as the screen composes it: its backdrop, the frozen desktop under a live page, and the drawing over them.</summary>
    private static SKBitmap Screen( Session session, Viewport view, InkColors? colors = null )
    {
        var scene = session.Document.Active;
        var png = DocumentRaster.Render( scene, session.Document.BackdropOf( scene ), view, Width, Height, Assets,
            id => session.Document.Assets.GetValueOrDefault( id ), colors: colors ?? Shown );

        return SKBitmap.Decode( png );
    }

    /// <summary>The export colours the overlay hands a picture of the shown page: the screen's desktop, and the page itself.</summary>
    private static InkColors Exported( Session session, Viewport view, InkColors? colors = null ) =>
        (colors ?? Shown)
        .OverScreen( view )
        .Over( session.Document.BackdropOf( session.Document.Active ) );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ACanvasExportSavedOrCopiedHasTheHaloTheScreenShows( bool live )
    {
        var (session, view) = live ? (LivePage( ), Frozen) : (BlackBoard( ), Live);
        var scene = session.Document.Active;

        using var screen = Screen( session, view );
        var result = await new ExportPreparationService( ).PrepareAsync( scene, session.Document.BackdropOf( scene ), view, Native, session.Document.Assets,
            Assets, false, TestContext.Current.CancellationToken, colors: Exported( session, view ) );

        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var export = SKBitmap.Decode( prepared.Png.ToArray( ) );

        Assert.True( IsWhiteHalo( screen ), "The screen's halo is white" );
        Assert.True( IsWhiteHalo( export ), "The canvas export's halo is white too" );
    }

    /// <summary>Over the live desktop the screen falls back to the text's colour; the export laid over a fresh capture must not read it.</summary>
    [Fact]
    public async Task AnAnnotatedExportOverAFreshCaptureHasTheHaloOfTheLiveDesktop( )
    {
        var session = LivePage( );
        var scene = session.Document.Active;
        var direct = new FakeDesktopCapture( new( FakeDesktopCapture.Solid( Width, Height, 0, 0, 0 ), true, null ) );

        using var screen = Screen( session, Live );
        var result = await new ExportPreparationService( direct ).PrepareAsync( scene, session.Document.BackdropOf( scene ), Live, Native,
            session.Document.Assets, Assets, true, TestContext.Current.CancellationToken, colors: Exported( session, Live ) );

        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var export = SKBitmap.Decode( prepared.Png.ToArray( ) );

        Assert.Equal( 1, direct.Calls );
        Assert.Equal( SKColors.Black, export.GetPixel( 5, 5 ) );
        Assert.False( IsWhiteHalo( screen ), "The screen's halo is the text's own black one" );
        Assert.False( IsWhiteHalo( export ), "The annotated export keeps it over the captured black desktop" );
    }

    [Fact]
    public async Task AnAnnotatedExportOverTheFrozenDesktopHasTheHaloTheScreenShows( )
    {
        var session = LivePage( );
        var scene = session.Document.Active;

        using var screen = Screen( session, Frozen );
        var result = await new ExportPreparationService( ).PrepareAsync( scene, session.Document.BackdropOf( scene ), Frozen, Native,
            session.Document.Assets, Assets, true, TestContext.Current.CancellationToken, colors: Exported( session, Frozen ) );

        var prepared = Assert.IsType<ReviewImage>( result.Value );
        using var export = SKBitmap.Decode( prepared.Png.ToArray( ) );

        Assert.True( IsWhiteHalo( screen ) );
        Assert.True( IsWhiteHalo( export ) );
    }

    /// <summary>Copy as image keeps a transparent picture, yet its text halo reads the board or frozen desktop the text was copied from.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CopyAsImageStaysTransparentWithTheHaloTheScreenShows( bool live )
    {
        var (session, view) = live ? (LivePage( ), Frozen) : (BlackBoard( ), Live);

        using var screen = Screen( session, view );
        var png = SelectionImageExporter.Render( session.Document.Active.Shapes, session.Document.Assets, Assets, 1, true,
            TestContext.Current.CancellationToken, Exported( session, view ) );

        using var copy = SKBitmap.Decode( png );

        Assert.Equal( 0, copy.GetPixel( 0, 0 ).Alpha );
        Assert.True( IsWhiteHalo( screen ), "The screen's halo is white" );
        Assert.True( IsWhiteHalo( copy ), "The copied picture's halo is white too" );
    }

    /// <summary>Pixels near white and drawn: a white halo, never yellow ink, which has little blue, nor a black board or desktop.</summary>
    private static bool IsWhiteHalo( SKBitmap pixels ) => Count( pixels, color => color.Alpha > 100 && Math.Min( color.Red, color.Blue ) > 150 ) > 40;

    /// <summary>Pixels near black and drawn, which on paper or over nothing are a black halo, not darkened yellow ink.</summary>
    private static bool IsBlackHalo( SKBitmap pixels ) =>
        Count( pixels, color => color.Alpha > 100 && Math.Max( color.Red, Math.Max( color.Green, color.Blue ) ) < 110 ) > 40;

    private static int Count( SKBitmap pixels, Func<SKColor, bool> match )
    {
        var count = 0;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                if ( match( pixels.GetPixel( x, y ) ) )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
