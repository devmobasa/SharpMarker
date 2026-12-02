using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>What the replay options do to a saved file: holds, size, uneven steps and what shows behind a live page.</summary>
public sealed class ReplayFileOptionsTests : IDisposable
{
    private const int Width = 64;

    private const int Height = 36;

    private static readonly ReplayFileOptions Plain = new( 0, 2, ReplaySize.Automatic, ReplayLivePage.White );

    private readonly string _folder = Directory.CreateTempSubdirectory( "wayscriber-replay-options" ).FullName;

    public void Dispose( ) => Directory.Delete( _folder, recursive: true );

    [Fact]
    public void HoldsAddToTheFirstAndLastDrawings( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), [600, 600], ReplayFormat.Mp4, Plain with { HoldFirstSeconds = 1, HoldLastSeconds = 5 } );

        Assert.Equal( [8, 3, 25], plan.Copies );
    }

    /// <summary>With no hold the file still ends on the last drawing, for one frame.</summary>
    [Fact]
    public void NoHoldStillEndsOnTheLastDrawing( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), [600, 600], ReplayFormat.Mp4, Plain with { HoldLastSeconds = 0 } );

        Assert.Equal( 2, plan.Steps[^1] );
        Assert.Equal( 1, plan.Copies[^1] );
    }

    [Theory]
    [InlineData( ReplaySize.Automatic, ReplayFormat.Mp4, 1920, 1080 )]
    [InlineData( ReplaySize.Automatic, ReplayFormat.Gif, 960, 540 )]
    [InlineData( ReplaySize.Screen, ReplayFormat.Mp4, 3840, 2160 )]
    [InlineData( ReplaySize.Screen, ReplayFormat.Gif, 3840, 2160 )]
    [InlineData( ReplaySize.P1080, ReplayFormat.Gif, 1920, 1080 )]
    [InlineData( ReplaySize.P720, ReplayFormat.Mp4, 1280, 720 )]
    [InlineData( ReplaySize.P540, ReplayFormat.Mp4, 960, 540 )]
    public void ASizeSetsTheFilesSize( ReplaySize size, ReplayFormat format, int width, int height )
    {
        var plan = ReplayPlan.For( new( 3840, 2160 ), [600], format, Plain with { Size = size } );

        Assert.Equal( (width, height), (plan.Width, plan.Height) );
    }

    /// <summary>A size names the shorter side, as video does, so an upright screen keeps its width.</summary>
    [Fact]
    public void ASizeOfAnUprightScreenIsItsShorterSide( )
    {
        var plan = ReplayPlan.For( new( 1080, 1920 ), [600], ReplayFormat.Mp4, Plain with { Size = ReplaySize.P720 } );

        Assert.Equal( (720, 1280), (plan.Width, plan.Height) );
    }

    [Fact]
    public void NoSizeEnlargesASmallScreen( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), [600], ReplayFormat.Mp4, Plain with { Size = ReplaySize.P1080 } );

        Assert.Equal( (640, 360), (plan.Width, plan.Height) );
    }

    /// <summary>A stroke growing at the slowest rate would look like a slideshow.</summary>
    [Fact]
    public void AnAnimatedFileRunsFastEnoughToSeeAStrokeGrow( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), [600, 600], ReplayFormat.Mp4, Plain with { AnimateStrokes = true } );

        Assert.Equal( 15, plan.FramesPerSecond );
        Assert.Equal( 9, plan.Copies[0] );
    }

    /// <summary>The frames of a step show the stroke growing, and a held first frame waits before it starts.</summary>
    [Fact]
    public void AStrokeGrowsInTheFileAfterTheFirstFrameHolds( )
    {
        var line = new LineShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = new( new( 200, 30, 30 ), 4, new( 200, 30, 30 ), 1, LineCap.Round, LineJoin.Round ),
            Start = new( 4, Height / 2f ),
            End = new( Width - 4, Height / 2f )
        };

        var blank = Request( ReplayFormat.Mp4, ReplayLivePage.White ).Frames[0] with { Shapes = [] };
        var request = Request( ReplayFormat.Mp4, ReplayLivePage.White ) with
        {
            Frames = [blank, blank with { Shapes = [line] }],
            StepMilliseconds = [600],
            Options = Plain with { HoldFirstSeconds = 1, AnimateStrokes = true }
        };

        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, ReplayFormat.Mp4, request.Options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var pictures = Pictures( written, plan );

        Assert.Equal( 15, plan.LeadFrames );
        Assert.Single( pictures.Take( plan.LeadFrames + 1 ).Distinct( ) );
        Assert.True( pictures.Distinct( ).Count( ) > 5, "The stroke did not grow" );
    }

    /// <summary>Each video frame's pixels as text, so frames can be compared.</summary>
    /// <summary>The same drawing on two pages comes out apart when one of them was moved, as each page shows in its own view.</summary>
    [Fact]
    public void EachPageShowsInItsOwnView( )
    {
        var request = Request( ReplayFormat.Mp4, ReplayLivePage.White, new Rgba( 90, 120, 150 ) );
        var page = request.Frames[0];
        var moved = page with { Id = SceneId.New( ) };
        var view = new Viewport( new( Width, Height ) ) { Offset = new( Width / 4f, 0 ) };
        var options = Plain with { HoldLastSeconds = 0 };
        var board = request with
        {
            Frames = [page, moved],
            StepMilliseconds = [1000],
            Options = options,
            PageViews = ImmutableDictionary<SceneId, Viewport>.Empty.Add( moved.Id, view )
        };

        var plan = ReplayPlan.For( board.View.Size, board.StepMilliseconds, ReplayFormat.Mp4, options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, board, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var pictures = Pictures( written, plan );

        Assert.NotEqual( pictures[0], pictures[^1] );
    }

    private static string[] Pictures( MemoryStream written, ReplayPlan plan )
    {
        var bytes = written.GetBuffer( );
        var size = plan.Width * plan.Height * 4;
        var pictures = new string[plan.Frames];
        for ( var index = 0; index < pictures.Length; index++ )
        {
            pictures[index] = Convert.ToHexString( bytes, index * size, size );
        }

        return pictures;
    }

    /// <summary>A file fades at a page change, peaking on the change, and keeps its length; a hard cut does not.</summary>
    [Theory]
    [InlineData( ReplayPageTransition.FadeBlack, 0 )]
    [InlineData( ReplayPageTransition.FadeWhite, 255 )]
    public void AFileFadesAtAPageChange( ReplayPageTransition transition, byte shade )
    {
        var request = Request( ReplayFormat.Mp4, ReplayLivePage.White, new Rgba( 90, 120, 150 ) );
        var page = request.Frames[0];
        var options = Plain with { Transition = transition, HoldLastSeconds = 0 };
        var board = request with
        {
            Frames = [page, page with { Id = SceneId.New( ) }],
            StepMilliseconds = [1000],
            Options = options
        };

        var plan = ReplayPlan.For( board.View.Size, board.StepMilliseconds, ReplayFormat.Mp4, options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, board, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var pictures = Pictures( written, plan );

        Assert.Equal( 15, plan.Copies[0] );
        Assert.Equal( 16, plan.Frames );
        Assert.Equal( pictures[0], pictures[10] );
        Assert.NotEqual( pictures[0], pictures[14] );
        Assert.Equal( shade, written.GetBuffer( )[15 * plan.Width * plan.Height * 4] );
    }

    /// <summary>A fade mixes into a copy, so a picture shown again after it is not left faded.</summary>
    [Fact]
    public void AFadeLeavesTheFramesOnEitherSideClear( )
    {
        var request = Request( ReplayFormat.Mp4, ReplayLivePage.White, new Rgba( 90, 120, 150 ) );
        var page = request.Frames[0];
        var options = Plain with { Transition = ReplayPageTransition.FadeBlack, AnimateStrokes = true };
        var board = request with
        {
            Frames = [page, page with { Id = SceneId.New( ) }],
            StepMilliseconds = [2000],
            Options = options
        };

        var plan = ReplayPlan.For( board.View.Size, board.StepMilliseconds, ReplayFormat.Mp4, options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, board, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var pictures = Pictures( written, plan );

        Assert.Equal( pictures[0], pictures[10] );
        Assert.Equal( pictures[0], pictures[^1] );
    }

    /// <summary>Each step gets its share of frames, from the file's rate, so real timing survives into the file.</summary>
    [Fact]
    public void UnevenStepsKeepTheirShare( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), [100, 1000, 500], ReplayFormat.Mp4, Plain with { HoldLastSeconds = 0 } );

        Assert.Equal( 10, plan.FramesPerSecond );
        Assert.Equal( [1, 10, 5, 1], plan.Copies );
    }

    [Theory]
    [InlineData( ReplayLivePage.White, ReplayFormat.Mp4, 255, 255 )]
    [InlineData( ReplayLivePage.Black, ReplayFormat.Mp4, 0, 255 )]
    [InlineData( ReplayLivePage.Black, ReplayFormat.Gif, 0, 255 )]
    [InlineData( ReplayLivePage.Transparent, ReplayFormat.Gif, 0, 0 )]
    [InlineData( ReplayLivePage.Transparent, ReplayFormat.Mp4, 255, 255 )]
    public void ALivePageGoesOnItsBackground( ReplayLivePage page, ReplayFormat format, byte shade, byte alpha )
    {
        var request = Request( format, page );
        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, format, request.Options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var pixels = written.GetBuffer( );
        Assert.Equal( (shade, alpha), (pixels[0], pixels[3]) );
    }

    /// <summary>An opaque board is the same whatever the option says: there is nothing to show through.</summary>
    [Fact]
    public void ABoardIgnoresTheLivePageBackground( )
    {
        var request = Request( ReplayFormat.Gif, ReplayLivePage.Transparent, new Rgba( 10, 20, 30 ) );
        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, ReplayFormat.Gif, request.Options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        Assert.Equal( 255, written.GetBuffer( )[3] );
    }

    /// <summary>The real encoder keeps what shows through: an empty corner stays clear and the drawing stays solid.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARealTransparentGifIsClearBehindTheDrawing( )
    {
        var version = await new ProcessRunner( )
            .RunAsync( "ffmpeg", ["-version"], new( TimeSpan.FromSeconds( 10 ) ), cancellationToken: TestContext.Current.CancellationToken );

        if ( !version.Success )
        {
            Assert.Skip( "ffmpeg is not installed." );
        }

        var request = Request( ReplayFormat.Gif, ReplayLivePage.Transparent );
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };

        var saved = await new ReplayExportService( new ProcessRunner( ) )
            .SaveAsync( request, capture, _ => null, null, null, TestContext.Current.CancellationToken );

        using var first = SKBitmap.Decode( saved.Path );
        Assert.Equal( 0, first.GetPixel( 1, 1 ).Alpha );
        Assert.Equal( 255, first.GetPixel( Width / 2, Height / 2 ).Alpha );
    }

    /// <summary>A replay of a box drawn twice on a page of the live desktop, or of a board of <paramref name="board"/>'s colour if one is given.</summary>
    private static SaveReplay Request( ReplayFormat format, ReplayLivePage page, Rgba? board = null )
    {
        var session = Session.Create( );
        if ( board is { } color )
        {
            session = session.WithPageOnSolidBoard( session.Document.Active, color );
        }

        var scene = session.Document.Active;
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( Width / 4f, Height / 4f ), 0 ),
            Style = new( new( 200, 30, 30 ), 2, new( 200, 30, 30 ), 1, LineCap.Round, LineJoin.Round ),
            Size = new( Width / 2f, Height / 2f )
        };

        var frames = ImmutableArray.Create( scene with { Shapes = [box] }, scene with { Shapes = [box] } );
        var options = Plain with { LivePage = page };

        return new( new( 1 ), session, scene.Id, frames, new( new( Width, Height ) ), format, [200], options, "Replay", "Board", "Page" );
    }
}
