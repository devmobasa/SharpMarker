using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Clipboard;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

/// <summary>Copy text from screen: the crop it reads, how Tesseract runs, what each failure reports, and that the text stays private.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ScreenTextTests
{
    // An 80 × 60 screenshot of a 40 × 30 output at scale 2.
    private static readonly byte[] Screen = ScenePngBuilder.Image( 80, 60, PngColor.Rgb, ( x, y ) => new SKColor( ( byte ) x, ( byte ) y, 90 ) );

    private static readonly Size2 Output = new( 40, 30 );

    [Theory]
    [InlineData( 10, 20, 110, 70, 800, 600,
        10, 20, 110, 70 )]
    [InlineData( 10, 20, 110, 70, 1600, 1200,
        20, 40, 220, 140 )]
    [InlineData( 10, 20, 110, 70, 1200, 900,
        15, 30, 165, 105 )]
    [InlineData( 10.2f, 20.6f, 13.1f, 24.5f, 800, 600,
        10, 20, 14, 25 )]
    [InlineData( -10, -10, 900, 700, 800, 600,
        0, 0, 800, 600 )]
    public void ARegionReadsEveryScreenPixelItTouchesAtTheScreenshotsOwnScale( float left, float top, float right, float bottom, int width, int height, int x0,
        int y0, int x1, int y1 )
    {
        Assert.Equal( new PixelCrop( x0, y0, x1, y1 ), ScreenTextService.PixelRegion( new( left, top, right, bottom ), new( 800, 600 ), width, height ) );
    }

    [Fact]
    public void ARegionOutsideTheScreenReadsNothing( )
    {
        Assert.Null( ScreenTextService.PixelRegion( new( 900, 700, 950, 750 ), new( 800, 600 ), 800, 600 ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task TesseractReadsTheCropFromStdinAndOnlyTheTrimmedTextReachesTheClipboard( )
    {
        using var engine = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\ncat > \"$0.png\"\nprintf '  Hello world \\n'\n" );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );
        var logger = new RecordingLogger( );

        var result = await Service( engine, copy, logger )
            .CopyAsync( Screen, new( 5, 5, 25, 15 ), Output, "eng+deu", TestContext.Current.CancellationToken );

        Assert.Equal( new ScreenTextResult( ScreenTextOutcome.Copied, 11 ), result );
        Assert.Equal( ["stdin", "stdout", "--oem", "1", "--psm", "6", "-l", "eng+deu", "--dpi", "300", "-c", "preserve_interword_spaces=1"],
            File.ReadAllLines( engine.Path + ".args" ) );

        using var crop = SKBitmap.Decode( engine.Path + ".png" );
        Assert.Equal( (40, 20), (crop.Width, crop.Height) );
        Assert.Equal( new SKColor( 10, 10, 90 ), crop.GetPixel( 0, 0 ) );
        Assert.Equal( "Hello world", File.ReadAllText( copy.Path + ".clip" ) );
        Assert.DoesNotContain( logger.Entries, entry => entry.Message.Contains( "Hello", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "echo \"Failed loading language 'deu'\" >&2\nexit 1\n", ScreenTextOutcome.LanguageMissing )]
    [InlineData( "echo 'Error opening data file /usr/share/tessdata/deu.traineddata' >&2\nexit 1\n", ScreenTextOutcome.LanguageMissing )]
    [InlineData( "echo 'Error during processing.' >&2\nexit 1\n", ScreenTextOutcome.EngineFailed )]
    [InlineData( "echo \"Failed loading language 'deu'\" >&2\necho 'Read with eng alone'\n", ScreenTextOutcome.LanguageMissing )]
    [InlineData( "printf '  \\n'\n", ScreenTextOutcome.Empty )]
    [InlineData( "head -c 1100000 /dev/zero | tr '\\0' a\n", ScreenTextOutcome.TooMuchText )]
    [Trait( "Category", "Linux" )]
    public async Task EachFailureIsNamedAndNothingReachesTheClipboard( string script, ScreenTextOutcome expected )
    {
        using var engine = new StandInTool( "cat > /dev/null\n" + script );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );

        var result = await Service( engine, copy )
            .CopyAsync( Screen, new( 5, 5, 25, 15 ), Output, "deu", TestContext.Current.CancellationToken );

        Assert.Equal( expected, result.Outcome );
        Assert.False( File.Exists( copy.Path + ".clip" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task InvalidBytesAreReplacedAndReported( )
    {
        using var engine = new StandInTool( "cat > /dev/null\nprintf '\\377 abc\\n'\n" );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );

        var result = await Service( engine, copy )
            .CopyAsync( Screen, new( 5, 5, 25, 15 ), Output, "eng", TestContext.Current.CancellationToken );

        Assert.Equal( new ScreenTextResult( ScreenTextOutcome.Copied, 5, true ), result );
        Assert.Equal( "\uFFFD abc", File.ReadAllText( copy.Path + ".clip" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AFailedCopyIsReportedWithoutLoggingTheText( )
    {
        using var engine = new StandInTool( "cat > /dev/null\nprintf 'Secret words\\n'\n" );
        using var copy = new StandInTool( "cat > /dev/null\necho 'no compositor' >&2\nexit 1\n" );
        var logger = new RecordingLogger( );

        var result = await Service( engine, copy, logger )
            .CopyAsync( Screen, new( 5, 5, 25, 15 ), Output, "eng", TestContext.Current.CancellationToken );

        Assert.Equal( ScreenTextOutcome.ClipboardFailed, result.Outcome );
        Assert.NotEmpty( logger.Warnings );
        Assert.DoesNotContain( logger.Entries, entry => entry.Message.Contains( "Secret", StringComparison.Ordinal ) );
    }

    [Fact]
    public async Task AMissingEngineIsNamedBeforeAnythingStarts( )
    {
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );
        var clipboard = new ClipboardService( TimeProvider.System, writer: copy.Path );
        var service = new ScreenTextService( NullLogger.Instance, TimeProvider.System, engine: "tesseract", clipboard: clipboard, searchPath: copy.Folder );

        var result = await service.CopyAsync( Screen, new( 5, 5, 25, 15 ), Output, "eng", TestContext.Current.CancellationToken );

        Assert.Equal( ScreenTextOutcome.EngineMissing, result.Outcome );
        Assert.False( File.Exists( copy.Path + ".clip" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARegionOffTheScreenStartsNothing( )
    {
        using var engine = new StandInTool( "touch \"$0.started\"\n" );
        using var copy = new StandInTool( "cat > \"$0.clip\"\n" );

        var result = await Service( engine, copy )
            .CopyAsync( Screen, new( 50, 40, 60, 50 ), Output, "eng", TestContext.Current.CancellationToken );

        Assert.Equal( ScreenTextOutcome.NoPixels, result.Outcome );
        Assert.False( File.Exists( engine.Path + ".started" ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ABareNameIsFoundOnTheSearchPathOnlyWhenExecutable( )
    {
        using var engine = new StandInTool( "exit 0\n", "tesseract" );
        File.WriteAllText( Path.Combine( engine.Folder, "plain" ), "" );

        Assert.True( ScreenTextService.OnPath( "tesseract", "/nonexistent:" + engine.Folder ) );
        Assert.False( ScreenTextService.OnPath( "plain", engine.Folder ) );
        Assert.False( ScreenTextService.OnPath( "tesseract", "/nonexistent" ) );
    }

    private static ScreenTextService Service( StandInTool engine, StandInTool copy, RecordingLogger? logger = null ) =>
        new( logger ?? new RecordingLogger( ), TimeProvider.System, engine: engine.Path,
            clipboard: new ClipboardService( TimeProvider.System, writer: copy.Path ) );

    [Theory]
    [InlineData( 2560, 1664, 1707, 1109 )]
    [InlineData( 5120, 2160, 2926, 1234 )]
    public void PixelCoverMatchesPngCoverAtFractionalDisplaySizes( int pixelWidth, int pixelHeight, int width, int height )
    {
        var png = ScenePngBuilder.Image( pixelWidth, pixelHeight, PngColor.Rgb, ScenePixels.Pattern );
        var desktop = CapturePixels.Decode( png )!.Value;
        var session = Session.Create( );
        var redactions = new Shape[]
        {
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 90 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Redaction ),
                Area = new( RedactionAreaKind.Rectangle, new( 220, 110 ) ),
                Mode = RedactionMode.Secure
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 440, 260 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Redaction ),
                Area = new( RedactionAreaKind.Ellipse, new( 180, 100 ) ),
                Mode = RedactionMode.Blur
            }
        };

        var active = session.Document.Active with { Shapes = [.. redactions] };
        session = session with { Document = session.Document with { Scenes = [active] } };
        var desktopId = new AssetId( new string( 'f', 64 ) );
        var view = new Viewport( new( width, height ) ) { Frozen = new( desktopId, true ) };
        var source = new ScreenTextSource( session, view, desktopId );

        var expectedPng = source.Covered( png, TestContext.Current.CancellationToken );
        var expected = CapturePixels.Decode( expectedPng.ToArray( ) )!.Value;
        var actual = source.Covered( desktop, TestContext.Current.CancellationToken );

        Assert.NotNull( actual );
        Assert.Equal( (expected.Width, expected.Height), (actual.Value.Width, actual.Value.Height) );
        Assert.True( expected.Bgra.Span.SequenceEqual( actual.Value.Bgra.Span ) );
    }

    [Fact]
    public void PixelCoverReturnsNullWhenDesktopBufferDoesNotMatchItsSize( )
    {
        var session = Session.Create( );
        var redaction = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 10, 10 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Redaction ),
            Area = new( RedactionAreaKind.Rectangle, new( 20, 20 ) ),
            Mode = RedactionMode.Secure
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Active with { Shapes = [redaction] }] } };
        var desktopId = new AssetId( new string( 'f', 64 ) );
        var view = new Viewport( new( 40, 30 ) ) { Frozen = new( desktopId, true ) };
        var source = new ScreenTextSource( session, view, desktopId );

        var covered = source.Covered( new RasterPixels( 40, 30, new byte[4] ), TestContext.Current.CancellationToken );

        Assert.Null( covered );
    }
}
