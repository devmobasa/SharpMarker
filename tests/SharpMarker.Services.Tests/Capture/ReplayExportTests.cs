using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Replay;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>A replay saved as a video: its plan, its privacy rule over every frame, and a real ffmpeg round trip where ffmpeg is installed.</summary>
public sealed class ReplayExportTests : IDisposable
{
    private const int Width = 640;

    private const int Height = 360;

    private static readonly Rgba Secret = new( 201, 17, 203 );

    private static readonly Viewport View = new( new( Width, Height ) );

    private readonly string _folder = Directory.CreateTempSubdirectory( "wayscriber-replay" ).FullName;

    public void Dispose( ) => Directory.Delete( _folder, recursive: true );

    private static Style Filled( Rgba color ) => new( color, 2, color, 1, LineCap.Round, LineJoin.Round );

    private static RectangleShape Box( Rgba color, float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = Filled( color ),
        Size = new( 100, 100 )
    };

    private static RedactionShape Cover( float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = Filled( new( 0, 0, 0 ) ),
        Area = new( RedactionAreaKind.Rectangle, new( 140, 140 ) ),
        Mode = RedactionMode.BlackOut
    };

    private static readonly ReplayFileOptions Options = new( 0, 2, ReplaySize.Automatic, ReplayLivePage.White );

    private static ImmutableArray<int> Even( int drawings, int milliseconds ) => [.. Enumerable.Repeat( milliseconds, drawings - 1 )];

    /// <summary>The colour of the board the replayed page is on.</summary>
    private static readonly Rgba BoardColor = new( 250, 250, 245 );

    private static ImmutableArray<Scene> Covered( params ImmutableArray<Scene> frames ) =>
        ReplayFrames.Covered( frames, KindCatalog.Create( ), new( new TestTextLayout( ), _ => null ) );

    private static SaveReplay Request( ImmutableArray<Scene> frames, ReplayFormat format )
    {
        var session = Session.Create( );
        var (document, _) = session.Document.WithSolidBoard( BoardColor );
        session = session with { Document = document };

        return new( new( 1 ), session, frames[0].Id, frames, View, format, Even( frames.Length, 200 ), Options, "Whiteboard - Page 1", "Whiteboard", "Page 1" );
    }

    private static ImmutableArray<Scene> Steps( params Shape[][] drawings )
    {
        var (_, board) = Session
            .Create( )
            .Document.WithSolidBoard( BoardColor );

        var page = Scene.Create( "Page", board: board );

        return [.. drawings.Select( shapes => page with { Shapes = [.. shapes] } )];
    }

    /// <summary>
    /// One palette for the whole file lets a GIF store only what changed. Its samples go ahead of the frames, so the encoder holds nothing waiting for it, as a
    /// palette of the whole video made it hold every frame until the end.
    /// </summary>
    [Fact]
    public void AGifBuildsOnePaletteFromSamplesAheadOfItsFrames( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), Even( 3, 200 ), ReplayFormat.Gif, Options );
        var filter = Assert
            .Single( plan.Commands( ReplayFormat.Gif, "out.gif" ) )
            .Single( argument => argument.Contains( "palettegen", StringComparison.Ordinal ) );

        Assert.Equal( [0, 1, 2], plan.PaletteDrawings );
        Assert.Contains( "trim=end_frame=3,palettegen=stats_mode=full", filter, StringComparison.Ordinal );
        Assert.Contains( "trim=start_frame=3,setpts=PTS-STARTPTS", filter, StringComparison.Ordinal );
        Assert.Contains( "diff_mode=rectangle", filter, StringComparison.Ordinal );
        Assert.DoesNotContain( "new=1", filter, StringComparison.Ordinal );
    }

    /// <summary>The samples spread across the replay, so colours of earlier steps and other pages are in the palette, ending on the last drawing.</summary>
    [Fact]
    public void ALongReplaySamplesItsWholeLength( )
    {
        var samples = ReplayPlan.For( new( 640, 360 ), Even( 1000, 200 ), ReplayFormat.Gif, Options ).PaletteDrawings;

        Assert.Equal( 16, samples.Length );
        Assert.Equal( 0, samples[0] );
        Assert.Equal( 999, samples[^1] );
        Assert.Equal( samples.Order( ), samples );
    }

    [Fact]
    public void AnMp4NeedsNoSamples( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), Even( 3, 200 ), ReplayFormat.Mp4, Options );

        Assert.Empty( plan.PaletteDrawings );
    }

    /// <summary>The samples go in first, and the rest of the stream is the file's frames.</summary>
    [Fact]
    public void AGifsStreamIsItsSamplesThenItsFrames( )
    {
        var frames = Steps( [], [Box( new( 200, 30, 30 ), 10, 10 )] );
        var request = Request( frames, ReplayFormat.Gif );
        var plan = ReplayPlan.For( View.Size, request.StepMilliseconds, ReplayFormat.Gif, request.Options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        Assert.Equal( (plan.PaletteDrawings.Length + plan.Frames) * plan.Width * plan.Height * 4, written.Length );
    }

    /// <summary>The samples never show: the file has its own frames and starts on the first drawing, not on one of them.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARealGifHasEveryFrameAndNoneOfItsSamples( )
    {
        if ( !await IsInstalled( "ffmpeg" ) )
        {
            Assert.Skip( "ffmpeg is not installed." );
        }

        var red = new Rgba( 200, 30, 30 );
        var frames = Steps( [], [Box( red, 10, 10 )], [Box( red, 10, 10 ), Box( new( 30, 30, 200 ), 200, 100 )] );
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };
        var request = Request( frames, ReplayFormat.Gif );

        var service = new ReplayExportService( new ProcessRunner( ) );
        var saved = await service.SaveAsync( request, capture, _ => null, null, null, TestContext.Current.CancellationToken );

        string[] count = ["-v", "error", "-count_frames", "-select_streams", "v:0", "-show_entries", "stream=nb_read_frames", "-of", "csv=p=0", saved.Path!];
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 30 ) );
        var probe = await new ProcessRunner( ).RunAsync( "ffprobe", count, limits, cancellationToken: TestContext.Current.CancellationToken );

        var plan = ReplayPlan.For( request.View.Size, request.StepMilliseconds, ReplayFormat.Gif, request.Options );
        Assert.Equal( plan.Frames, int.Parse( probe.Text.Trim( ).TrimEnd( ',' ), System.Globalization.CultureInfo.InvariantCulture ) );

        using var first = SKBitmap.Decode( saved.Path );
        Assert.True( first.GetPixel( 20, 20 ).Red > 230, "The first frame shows a drawing from later on" );
    }

    [Theory]
    [InlineData( 1920, 1080, ReplayFormat.Mp4, 1920, 1080 )]
    [InlineData( 2560, 1441, ReplayFormat.Mp4, 1920, 1080 )]
    [InlineData( 1921, 1081, ReplayFormat.Gif, 960, 540 )]
    public void APlanFitsTheFormatWithEvenSides( int width, int height, ReplayFormat format, int expectedWidth, int expectedHeight )
    {
        var plan = ReplayPlan.For( new( width, height ), Even( 4, 600 ), format, Options );

        Assert.Equal( (expectedWidth, expectedHeight), (plan.Width, plan.Height) );
    }

    [Fact]
    public void EachStepLastsItsTimeAndTheLastHoldsAndALongHistoryThins( )
    {
        var plan = ReplayPlan.For( new( 640, 360 ), Even( 10, 600 ), ReplayFormat.Mp4, Options );

        Assert.Equal( 5, plan.FramesPerSecond );
        Assert.Equal( 3, plan.Copies[0] );
        Assert.Equal( 9 * 3 + 10, plan.Frames );

        var thinned = ReplayPlan.For( new( 640, 360 ), Even( 50_000, 100 ), ReplayFormat.Mp4, Options );

        Assert.True( thinned.Frames <= 3100 );
        Assert.Equal( 49_999, thinned.Steps[^1] );
        Assert.Equal( 0, thinned.Steps[0] );
    }

    /// <summary>On a board, each page's frames carry that page's redactions and no other's.</summary>
    [Fact]
    public void EachPageCarriesItsOwnFinalRedactions( )
    {
        var secret = Box( Secret, 100, 100 );
        var cover = Cover( 80, 80 );
        var first = Steps( [], [secret, cover] );
        var second = Steps( [], [secret] );
        var page = SceneId.New( );
        var other = second.Select( frame => frame with { Id = page } );

        var frames = Covered( [.. first, .. other] );

        Assert.Equal( [true, true, false, false], frames.Select( frame => frame.Shapes.Any( shape => shape.Id == cover.Id ) ) );
    }

    /// <summary>A step shorter than a video frame cannot have one of its own: the replay shows fewer drawings and still keeps to its time.</summary>
    [Theory]
    [InlineData( ReplayFormat.Mp4, 300 )]
    [InlineData( ReplayFormat.Gif, 150 )]
    public void AFittedReplayKeepsItsLengthWhenStepsAreShorterThanAFrame( ReplayFormat format, int drawings )
    {
        var plan = ReplayPlan.For( View.Size, Even( 1000, 10 ), format, Options );

        Assert.Equal( drawings, plan.Steps.Length );
        Assert.Equal( 1, plan.Copies[0] );
        Assert.Equal( 999, plan.Steps[^1] );
    }

    /// <summary>A range that ends before the redaction was drawn still carries it: the redaction comes from the page's end, not the range's.</summary>
    [Fact]
    public void ARangeEndingBeforeARedactionStillCarriesIt( )
    {
        var secret = Box( Secret, 100, 100 );
        var cover = Cover( 80, 80 );

        var frames = Covered( Steps( [], [secret], [secret, cover] ) );

        Assert.Equal( 3, frames.Length );
        Assert.All( frames, frame => Assert.Equal( cover.Id, frame.Shapes[^1].Id ) );
    }

    /// <summary>A stroke growing under a redaction stays under it, frame by frame: an animated file keeps the rule of the file.</summary>
    [Fact]
    public void AStrokeGrowingUnderARedactionNeverShows( )
    {
        var secret = new LineShape { Id = ShapeId.New( ), Placement = default, Style = Filled( Secret ), Start = new( 90, 90 ), End = new( 210, 210 ) };
        var cover = Cover( 80, 80 );
        var frames = Covered( Steps( [], [secret], [secret, cover] ) );
        var options = Options with { AnimateStrokes = true };
        var request = Request( frames, ReplayFormat.Mp4 ) with { Options = options };
        var plan = ReplayPlan.For( View.Size, request.StepMilliseconds, ReplayFormat.Mp4, options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var bytes = written.GetBuffer( ).AsSpan( 0, ( int ) written.Length );
        Assert.Equal( plan.Frames * Width * Height * 4, bytes.Length );
        for ( var index = 0; index < bytes.Length; index += 4 )
        {
            var seen = bytes[index] == Secret.B && bytes[index + 1] == Secret.G && bytes[index + 2] == Secret.R;

            Assert.False( seen, "The secret shows" );
        }
    }

    /// <summary>The rule of the file: what a redaction covers at the end never shows, even in frames from before the redaction was drawn.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NoFrameShowsWhatTheFinalDrawingRedacts( bool moved )
    {
        var frames = Covered( moved ? MovedWithItsCover( ) : CoveredLast( ) );
        var request = Request( frames, ReplayFormat.Mp4 );
        var plan = ReplayPlan.For( View.Size, Even( frames.Length, 200 ), ReplayFormat.Mp4, Options );
        using var written = new MemoryStream( );

        ReplayExportService.WriteFrames( written, request, plan, _ => null, null, null, TestContext.Current.CancellationToken );

        var bytes = written.GetBuffer( ).AsSpan( 0, ( int ) written.Length );
        Assert.Equal( plan.Frames * Width * Height * 4, bytes.Length );
        for ( var index = 0; index < bytes.Length; index += 4 )
        {
            var seen = bytes[index] == Secret.B && bytes[index + 1] == Secret.G && bytes[index + 2] == Secret.R;
            Assert.False( seen );
        }
    }

    private static ImmutableArray<Scene> CoveredLast( )
    {
        var secret = Box( Secret, 100, 100 );

        return Steps( [], [secret], [secret, Cover( 80, 80 )] );
    }

    /// <summary>A secret and its cover that moved together: the cover where it ends up leaves the secret bare where it was.</summary>
    private static ImmutableArray<Scene> MovedWithItsCover( )
    {
        var secret = Box( Secret, 100, 100 );
        var cover = Cover( 80, 80 );
        var movedSecret = secret with { Placement = new( new( 400, 100 ), 0 ) };
        var movedCover = cover with { Placement = new( new( 380, 80 ), 0 ) };

        return Steps( [], [secret], [secret, cover], [movedSecret, movedCover] );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ARealEncoderMakesAFileWithEveryFrameAndRemovesItsTemporaryFile( )
    {
        if ( !await IsInstalled( "ffmpeg" ) )
        {
            Assert.Skip( "ffmpeg is not installed." );
        }

        var red = Box( new( 200, 30, 30 ), 10, 10 );
        var frames = Steps( [], [red], [red, Box( new( 30, 30, 200 ), 200, 100 )] );
        var progress = new List<int>( );
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };

        var saved = await new ReplayExportService( new ProcessRunner( ) ).SaveAsync( Request( frames, ReplayFormat.Mp4 ), capture, _ => null, null,
            ( done, _ ) => progress.Add( done ), TestContext.Current.CancellationToken );

        Assert.NotNull( saved.Path );
        Assert.Equal( ".mp4", Path.GetExtension( saved.Path ) );
        Assert.Single( Directory.GetFiles( _folder ) );
        Assert.Equal( [1, 2, 3], progress );

        string[] count = ["-v", "error", "-count_frames", "-select_streams", "v:0", "-show_entries", "stream=nb_read_frames", "-of", "csv=p=0", saved.Path!];
        var limits = new ProcessLimits( TimeSpan.FromSeconds( 30 ) );
        var probe = await new ProcessRunner( ).RunAsync( "ffprobe", count, limits, cancellationToken: TestContext.Current.CancellationToken );

        var plan = ReplayPlan.For( View.Size, Even( frames.Length, 200 ), ReplayFormat.Mp4, Options );
        Assert.Equal( plan.Frames, int.Parse( probe.Text.Trim( ).TrimEnd( ',' ), System.Globalization.CultureInfo.InvariantCulture ) );
    }

    /// <summary>A pipe that fills must not move rendering to another thread: frames this size fill it many times over.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ALongReplayThatFillsThePipeStillFinishes( )
    {
        if ( !await IsInstalled( "ffmpeg" ) )
        {
            Assert.Skip( "ffmpeg is not installed." );
        }

        var large = new Viewport( new( 1280, 720 ) );
        var drawings = Enumerable
            .Range( 0, 12 )
            .Select( index => new Shape[] { Box( new( 200, 30, 30 ), 10 + index * 20, 10 ) } )
            .ToArray( );

        var request = Request( Steps( drawings ), ReplayFormat.Mp4 ) with { View = large };
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        limit.CancelAfter( TimeSpan.FromMinutes( 1 ) );

        var saved = await new ReplayExportService( new ProcessRunner( ) ).SaveAsync( request, capture, _ => null, null, null, limit.Token );

        Assert.NotNull( saved.Path );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task AMissingEncoderSaysSoAndLeavesNothing( )
    {
        var frames = Steps( [], [Box( Secret, 10, 10 )] );
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };

        var service = new ReplayExportService( new ProcessRunner( ), encoder: "wayscriber-no-such-program" );

        var saved = await service.SaveAsync( Request( frames, ReplayFormat.Gif ), capture, _ => null, null, null, TestContext.Current.CancellationToken );

        Assert.Null( saved.Path );
        Assert.Equal( "Install ffmpeg to save a replay", saved.Notice.Format( UiText.English ) );
        Assert.Empty( Directory.GetFiles( _folder ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task ACancelledSaveLeavesNothing( )
    {
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => new ReplayExportService( new ProcessRunner( ) ).SaveAsync(
            Request( Steps( [], [Box( Secret, 10, 10 )] ), ReplayFormat.Mp4 ), capture, _ => null, null, null, stop.Token ) );

        Assert.Empty( Directory.GetFiles( _folder ) );
    }

    /// <summary>
    /// A replay moved into the screenshot folder whose flush then failed is saved: its path comes back with a warning. It once came back
    /// as a failure, although the file was in the folder.
    /// </summary>
    [Fact]
    public async Task AReplayWhoseFolderFlushFailedIsSavedWithAWarning( )
    {
        var capture = new CaptureConfig { ScreenshotDirectory = _folder };
        var unflushed = Config.Storage.FileOperations.Durable with { FlushDirectory = _ => throw new IOException( "Flush failed" ) };
        var service = new ReplayExportService( new EncodingRunner( ), new CaptureFileSaver( unflushed ) );

        var saved = await service.SaveAsync( Request( Steps( [], [Box( Secret, 10, 10 )] ), ReplayFormat.Mp4 ), capture, _ => null, null, null,
            TestContext.Current.CancellationToken );

        Assert.Equal( _folder, Path.GetDirectoryName( saved.Path ) );
        Assert.True( File.Exists( saved.Path ) );
        Assert.Equal( "Replay saved, but the folder could not be confirmed on disk.", saved.Notice.Format( UiText.English ) );
    }

    /// <summary>Writes a file where the encoder's last argument says, as ffmpeg does, without reading the frames.</summary>
    private sealed class EncodingRunner : IProcessRunner
    {
        public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
            CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
        {
            File.WriteAllBytes( arguments[^1], [1] );

            return Task.FromResult( new ProcessResult( 0, [], "" ) );
        }
    }

    private static async Task<bool> IsInstalled( string program )
    {
        var result = await new ProcessRunner( ).RunAsync( program, ["-version"], new( TimeSpan.FromSeconds( 10 ) ) );

        return result.Failure != ProcessFailure.Start;
    }
}
