using SharpMarker.Desktop;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.Storage.Streams;

namespace SharpMarker.App.Windows.Tests;

public sealed class WindowsVideoEncoderTests
{
    [Fact]
    public Task UnpackagedEncoderProducesPlayableVideoOnlyH264FromTimedBgraFrames( ) =>
        VerifyClipAsync( ( scratch, stop ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format, Frames( ), Origin + TimeSpan.FromMilliseconds( 550 ), stop ) );

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public Task SelectedDisplayFrameStreamProducesAPlayableBoundedClip( ) => VerifyClipAsync( async ( scratch, stop ) =>
    {
        var frames = Frames( );
        var input = frames.SelectMany( frame => new[]
        {
            DisplayFrame( frame ),
            DisplayFrame( frame with { Timestamp = frame.Timestamp + TimeSpan.FromMilliseconds( 10 ) } )
        } );
        var stream = new SyntheticFrames( input );

        var result = await WindowsVideoClip.EncodeAsync( stream, Target, scratch, Format, frames.Length, stop );

        Assert.Null( result.Failure );
        Assert.Equal( frames.Length, result.Frames );
        Assert.Equal( frames.Length - 1, result.Skipped );
        Assert.Equal( Target, stream.Requested );
        Assert.Equal( 1, stream.Starts );
    } );

    [Fact]
    public async Task ChangedDisplayRevisionStopsTheClipWithoutWritingScratch( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream( );
        var frames = Frames( ).Select( DisplayFrame ).ToArray( );
        frames[1] = frames[1] with { Target = Target with { Revision = Target.Revision + 1 } };

        var result = await WindowsVideoClip.EncodeAsync( new SyntheticFrames( frames ), Target, scratch, Format, frames.Length,
            TestContext.Current.CancellationToken );

        Assert.Equal( WorkerNoticeId.CaptureDisplayChanged, result.Failure );
        Assert.Equal( 1, result.Frames );
        Assert.Equal( 0ul, scratch.Size );
    }

    [Fact]
    public async Task ASourceFailureOrCancellationProducesNoScratchVideo( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream( );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var frame = DisplayFrame( Frames( )[0] );
        var interrupted = await WindowsVideoClip.EncodeAsync( new SyntheticFrames( [frame], WorkerNoticeId.CaptureTargetClosed ),
            Target, scratch, Format, 8, cancel.Token );
        Assert.Equal( WorkerNoticeId.CaptureTargetClosed, interrupted.Failure );
        Assert.Equal( 0ul, scratch.Size );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => WindowsVideoClip.EncodeAsync(
            new SyntheticFrames( [frame], afterFrame: cancel.Cancel ), Target, scratch, Format, 8, cancel.Token ) );
        Assert.Equal( 0ul, scratch.Size );
    }

    [Fact]
    public async Task TheBufferBudgetIsCheckedBeforeStartingTheDisplaySource( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream( );
        var stream = new SyntheticFrames( [] );
        var target = new PreviewDisplayCaptureTarget( Target.Display with { Bounds = new( 0, 0, 3840, 2160 ) }, Target.Revision );
        var format = Format with { Width = 3840, Height = 2160 };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>( ( ) =>
            WindowsVideoClip.EncodeAsync( stream, target, scratch, format, 8, TestContext.Current.CancellationToken ) );
        Assert.Equal( 0, stream.Starts );
        Assert.Equal( 0ul, scratch.Size );
    }

    [Fact]
    public void ThePacerUsesCaptureTimeBucketsAndRejectsOutOfOrderFrames( )
    {
        var pace = new WindowsFramePacer( TimeSpan.FromMilliseconds( 50 ) );
        Assert.True( pace.Accept( Origin ) );
        Assert.False( pace.Accept( Origin ) );
        Assert.False( pace.Accept( Origin - TimeSpan.FromTicks( 1 ) ) );
        Assert.False( pace.Accept( Origin + TimeSpan.FromMilliseconds( 49 ) ) );
        Assert.True( pace.Accept( Origin + TimeSpan.FromMilliseconds( 55 ) ) );
        Assert.False( pace.Accept( Origin + TimeSpan.FromMilliseconds( 75 ) ) );
        Assert.True( pace.Accept( Origin + TimeSpan.FromMilliseconds( 100 ) ) );
    }

    private static async Task VerifyClipAsync( Func<IRandomAccessStream, CancellationToken, Task> encode )
    {
        RequireWindows( );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( ClipDeadline );
        var stop = deadline.Token;
        var path = Path.Combine( Path.GetTempPath( ), $"wayscriber-video-proof-{Guid.NewGuid( ):N}.mp4" );
        using ( File.Open( path, FileMode.CreateNew ) )
        {
        }

        try
        {
            var file = await StepAsync( "file lookup", ( ) => StorageFile
                .GetFileFromPathAsync( path )
                .AsTask( stop ) );

            var scratch = await StepAsync( "file open", ( ) => file
                .OpenAsync( FileAccessMode.ReadWrite )
                .AsTask( stop ) );

            await EncodeIntoAsync( scratch, encode, stop );

            var clip = await StepAsync( "clip open", ( ) => MediaClip
                .CreateFromFileAsync( file )
                .AsTask( stop ) );

            var video = clip.GetVideoEncodingProperties( );
            Assert.Equal( MediaEncodingSubtypes.H264, video.Subtype );
            Assert.Equal( (( uint ) Width, ( uint ) Height), (video.Width, video.Height) );
            Assert.Empty( clip.EmbeddedAudioTracks );
            Assert.InRange( clip.OriginalDuration.TotalMilliseconds, 500, 600 );
            var composition = new MediaComposition( );
            composition.Clips.Add( clip );

            var early = await StepAsync( "early frame decode", ( ) => DecodeFrameAsync( composition, TimeSpan.FromMilliseconds( 75 ), stop ) );
            var late = await StepAsync( "late frame decode", ( ) => DecodeFrameAsync( composition, TimeSpan.FromMilliseconds( 475 ), stop ) );
            AssertChannels( early, 12, red: true, green: false );
            AssertChannels( early, Height - 12, red: false, green: false );
            AssertChannels( late, 12, red: false, green: true );
        }
        finally
        {
            DeleteScratch( path );
        }
    }

    /// <summary>
    /// Encodes into the scratch stream and closes it, each within the step limit. When encoding fails, the stream is closed quietly, so
    /// the encoding failure is the one reported.
    /// </summary>
    private static async Task EncodeIntoAsync( IRandomAccessStream scratch, Func<IRandomAccessStream, CancellationToken, Task> encode,
        CancellationToken stop )
    {
        try
        {
            await StepAsync( "encoding", ( ) => encode( scratch, stop ) );
        }
        catch ( Exception )
        {
            await CloseQuietlyAsync( scratch );

            throw;
        }

        await StepAsync( "scratch close", ( ) => Task.Run( scratch.Dispose ) );
    }

    /// <summary>
    /// Runs one step of the clip's round trip, starting it on the thread pool so that a call that stalls before it returns its task is
    /// bounded too, and names the step when it does not end. The deadline's cancellation asks the Windows operation to stop, which a
    /// stuck Media Foundation operation can ignore: once, on a shared runner, the encoding test then hung until the blame collector killed
    /// the test host after five minutes, and the log could not say which step had stuck.
    /// </summary>
    private static Task<T> StepAsync<T>( string step, Func<Task<T>> start ) => StepAsync( step, start, StepLimit );

    private static async Task<T> StepAsync<T>( string step, Func<Task<T>> start, TimeSpan limit )
    {
        var work = Task.Run( start );
        await StepAsync( step, work, limit );

        return await work;
    }

    private static Task StepAsync( string step, Func<Task> start ) => StepAsync( step, start, StepLimit );

    private static Task StepAsync( string step, Func<Task> start, TimeSpan limit ) => StepAsync( step, Task.Run( start ), limit );

    /// <summary>
    /// Waits for <paramref name="work"/> at most <paramref name="limit"/>. Only the limit running out is reported as the step not ending;
    /// a failure of the step itself, its own timeout included, goes on as it is.
    /// </summary>
    private static async Task StepAsync( string step, Task work, TimeSpan limit )
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var ended = await Task.WhenAny( work, Task.Delay( limit, timer.Token ) );
        await timer.CancelAsync( );

        if ( ended != work )
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested( );

            throw new TimeoutException( $"The clip's {step} did not end within {limit.TotalSeconds} seconds." );
        }

        await work;
    }

    /// <summary>
    /// Closes the scratch stream within the step limit and ignores how that goes, observing a failed close so it is not reported later:
    /// a stuck encoder may still hold the stream, and the encoding failure is the one that matters.
    /// </summary>
    private static async Task CloseQuietlyAsync( IRandomAccessStream scratch )
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var closing = Task.Run( scratch.Dispose );
        _ = closing.ContinueWith( static closed => _ = closed.Exception, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );

        await Task.WhenAny( closing, Task.Delay( StepLimit, timer.Token ) );
        await timer.CancelAsync( );
    }

    /// <summary>Deletes the scratch file; a stuck step may still hold it, and the failure that got here matters more than the file.</summary>
    private static void DeleteScratch( string path )
    {
        try
        {
            File.Delete( path );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The temporary folder keeps it.
        }
    }

    /// <summary>
    /// A step that never ends stays pending, then fails once its limit runs out and names itself, rather than holding the test host until
    /// it is killed. The watchdog keeps this test from hanging if the helper ever waits for the step itself.
    /// </summary>
    [Fact]
    public async Task AStepThatNeverEndsFailsNamingItOnceItsLimitRunsOut( )
    {
        var never = new TaskCompletionSource( );

        var failing = StepAsync( "encoding", never.Task, TestStepLimit );
        var pendingAtStart = !failing.IsCompleted;
        var ended = await Task.WhenAny( failing, Task.Delay( TestWatchdog, TestContext.Current.CancellationToken ) );

        Assert.True( pendingAtStart );
        Assert.Same( failing, ended );
        var thrown = await Assert.ThrowsAsync<TimeoutException>( ( ) => failing );
        Assert.Contains( "encoding", thrown.Message, StringComparison.Ordinal );
    }

    /// <summary>
    /// A step whose start blocks before it even returns its task is bounded too, because each kind of step starts on the thread pool: a
    /// stalled Windows call that never returns its operation cannot hold the test past the limit. The watchdog is armed and the steps are
    /// called from the thread pool first, so a helper that started steps inline would fail this test instead of hanging it.
    /// </summary>
    [Fact]
    public async Task StepsWhoseStartBlocksFailNamingThemselvesOnceTheirLimitRunsOut( )
    {
        var stop = TestContext.Current.CancellationToken;
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var watchdog = Task.Delay( TestWatchdog, stop );

        try
        {
            var operation = Task.Run( ( ) => StepAsync( "file open", ( ) => BlockThenReturn( release, 1 ), TestStepLimit ), stop );
            var action = Task.Run( ( ) => StepAsync( "encoding", ( ) => BlockThenReturn( release, 1 ) as Task, TestStepLimit ), stop );
            var both = Task.WhenAll( Settled( operation ), Settled( action ) );
            var ended = await Task.WhenAny( both, watchdog );

            Assert.Same( both, ended );
            var operationFailure = await Assert.ThrowsAsync<TimeoutException>( ( ) => operation );
            var actionFailure = await Assert.ThrowsAsync<TimeoutException>( ( ) => action );
            Assert.Contains( "file open", operationFailure.Message, StringComparison.Ordinal );
            Assert.Contains( "encoding", actionFailure.Message, StringComparison.Ordinal );
        }
        finally
        {
            release.TrySetResult( );
        }
    }

    /// <summary>Blocks the calling thread until <paramref name="release"/> completes, as a stalled Windows call would, then returns.</summary>
    private static Task<int> BlockThenReturn( TaskCompletionSource release, int value )
    {
        release.Task.Wait( TestContext.Current.CancellationToken );

        return Task.FromResult( value );
    }

    /// <summary>Completes when <paramref name="work"/> ends, however it ends.</summary>
    private static Task Settled( Task work ) => work.ContinueWith( static _ => { }, CancellationToken.None,
        TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default );

    /// <summary>A step that fails with its own timeout is reported as that failure, not as the step limit running out.</summary>
    [Fact]
    public async Task AStepsOwnTimeoutIsNotReportedAsTheStepLimit( )
    {
        var own = new TimeoutException( "the operation's own timeout" );

        var thrown = await Assert.ThrowsAsync<TimeoutException>( ( ) => StepAsync( "encoding", Task.FromException( own ), TestStepLimit ) );

        Assert.Same( own, thrown );
    }

    [Fact]
    public async Task RefusesMalformedFramesAndTimestampsBeforeWriting( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream( );
        var stop = TestContext.Current.CancellationToken;
        var pixels = Frames( )[0].Pixels;
        var first = new WindowsVideoFrame( Origin, pixels );
        await Assert.ThrowsAsync<ArgumentException>( ( ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format, [first, first], Origin + TimeSpan.FromSeconds( 1 ), stop ) );
        await Assert.ThrowsAsync<ArgumentException>( ( ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format, [first], Origin, stop ) );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => WindowsVideoEncoder.EncodeAsync( scratch, Format,
            [first with { Pixels = pixels with { Bgra = new byte[4] } }], Origin + TimeSpan.FromSeconds( 1 ), stop ) );
        await Assert.ThrowsAsync<ArgumentException>( ( ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format with { Width = Width - 1 }, [first], Origin + TimeSpan.FromSeconds( 1 ), stop ) );
        Assert.Equal( 0ul, scratch.Size );
    }

    [Fact]
    public async Task CancelledEncodeLeavesScratchUntouched( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format, Frames( ), Origin + TimeSpan.FromMilliseconds( 550 ), new( true ) ) );
        Assert.Equal( 0ul, scratch.Size );
    }

    [Fact]
    public async Task EncoderDoesNotOverwriteExistingScratchBytes( )
    {
        RequireWindows( );
        using var scratch = new InMemoryRandomAccessStream { Size = 1 };
        await Assert.ThrowsAsync<ArgumentException>( ( ) => WindowsVideoEncoder.EncodeAsync( scratch, Format, Frames( ),
            Origin + TimeSpan.FromMilliseconds( 550 ), TestContext.Current.CancellationToken ) );
        Assert.Equal( 1ul, scratch.Size );
    }

    private static void RequireWindows( ) =>
        Assert.SkipUnless( OperatingSystem.IsWindowsVersionAtLeast( 10, 0, 19041 ), "The encoder requires the Windows media runtime." );

    private static WindowsVideoFrame[] Frames( )
    {
        var frames = new WindowsVideoFrame[8];
        for ( var index = 0; index < frames.Length; index++ )
        {
            var pixels = new byte[Width * Height * 4];
            for ( var y = 0; y < Height; y++ )
            {
                var top = y < Height / 2;
                var late = index >= 4;
                for ( var x = 0; x < Width; x++ )
                {
                    var i = (y * Width + x) * 4;
                    pixels[i] = top ? ( byte ) 15 : ( byte ) 225;
                    pixels[i + 1] = top && late ? ( byte ) 225 : ( byte ) 15;
                    pixels[i + 2] = top && !late ? ( byte ) 225 : ( byte ) 15;
                    pixels[i + 3] = 255;
                }
            }

            var offset = TimeSpan.FromMilliseconds( index * 50 + (index >= 4 ? 150 : 0) );
            frames[index] = new( Origin + offset, new RasterPixels( Width, Height, pixels ) );
        }

        return frames;
    }

    private static async Task<byte[]> DecodeFrameAsync( MediaComposition composition, TimeSpan time, CancellationToken stop )
    {
        using var thumbnail = await composition.GetThumbnailAsync( time, Width, Height, VideoFramePrecision.NearestFrame ).AsTask( stop );
        var decoder = await BitmapDecoder.CreateAsync( thumbnail ).AsTask( stop );
        Assert.Equal( (( uint ) Width, ( uint ) Height), (decoder.PixelWidth, decoder.PixelHeight) );
        var data = await decoder.GetPixelDataAsync( BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform( ),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage ).AsTask( stop );

        return data.DetachPixelData( );
    }

    private static void AssertChannels( byte[] pixels, int y, bool red, bool green )
    {
        var i = (y * Width + Width / 2) * 4;
        Assert.InRange( pixels[i], red || green ? 0 : 170, red || green ? 60 : 255 );
        Assert.InRange( pixels[i + 1], green ? 170 : 0, green ? 255 : 60 );
        Assert.InRange( pixels[i + 2], red ? 170 : 0, red ? 255 : 60 );
    }

    private static PreviewDisplayCaptureFrame DisplayFrame( WindowsVideoFrame frame ) => new( Target, frame.Timestamp, frame.Pixels );

    private sealed class SyntheticFrames( IEnumerable<PreviewDisplayCaptureFrame> frames, WorkerNoticeId? failure = null,
        Action? afterFrame = null ) : IWindowsDisplayFrameSource
    {
        internal int Starts { get; private set; }

        internal PreviewDisplayCaptureTarget? Requested { get; private set; }

        public Task<WindowsDisplayFramesResult> ReadFramesAsync( PreviewDisplayCaptureTarget target, TimeSpan interval,
            Func<PreviewDisplayCaptureFrame, bool> accept, CancellationToken stop )
        {
            Starts++;
            Requested = target;
            var pacer = new WindowsFramePacer( interval );
            long delivered = 0;
            long skipped = 0;
            foreach ( var frame in frames )
            {
                stop.ThrowIfCancellationRequested( );
                if ( !pacer.Accept( frame.CapturedAt ) )
                {
                    skipped++;

                    continue;
                }

                delivered++;
                if ( !accept( frame ) )
                {
                    break;
                }

                afterFrame?.Invoke( );
            }

            stop.ThrowIfCancellationRequested( );

            return Task.FromResult( new WindowsDisplayFramesResult( delivered, skipped, failure ) );
        }
    }

    private static readonly PreviewDisplayCaptureTarget Target = new( new( 17, "Synthetic monitor", new( -96, 0, Width, Height ), 1.5, 1.5 ), 33 );

    private const int Width = 96;

    private const int Height = 64;

    private static readonly WindowsVideoFormat Format = new( Width, Height, 20, 400_000 );

    private static readonly TimeSpan Origin = TimeSpan.FromSeconds( 10 );

    /// <summary>How long the clip round trip may take on a busy hosted Windows runner before cancelling the media operation.</summary>
    private static readonly TimeSpan ClipDeadline = TimeSpan.FromSeconds( 60 );

    /// <summary>
    /// How long one step may take before the test fails naming it: past the clip's 60-second deadline, so a step that honours its
    /// cancellation ends first.
    /// </summary>
    private static readonly TimeSpan StepLimit = TimeSpan.FromSeconds( 75 );

    /// <summary>The step limit the helper's own tests use.</summary>
    private static readonly TimeSpan TestStepLimit = TimeSpan.FromMilliseconds( 200 );

    /// <summary>How long the helper's tests wait for it before they call it stuck.</summary>
    private static readonly TimeSpan TestWatchdog = TimeSpan.FromSeconds( 10 );
}
