using SharpMarker.DesktopPreview;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Storage;
using Windows.Storage.Streams;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsVideoEncoderTests
{
    [Fact]
    public Task UnpackagedEncoderProducesPlayableVideoOnlyH264FromTimedBgraFrames( ) =>
        VerifyClipAsync( ( scratch, stop ) =>
            WindowsVideoEncoder.EncodeAsync( scratch, Format, Frames( ), Origin + TimeSpan.FromMilliseconds( 550 ), stop ) );

    [Fact]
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
        deadline.CancelAfter( TimeSpan.FromSeconds( 20 ) );
        var stop = deadline.Token;
        var path = Path.Combine( Path.GetTempPath( ), $"wayscriber-video-proof-{Guid.NewGuid( ):N}.mp4" );
        using ( File.Open( path, FileMode.CreateNew ) )
        {
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync( path ).AsTask( stop );
            using ( var scratch = await file.OpenAsync( FileAccessMode.ReadWrite ).AsTask( stop ) )
            {
                await encode( scratch, stop );
            }

            var clip = await MediaClip.CreateFromFileAsync( file ).AsTask( stop );
            var video = clip.GetVideoEncodingProperties( );
            Assert.Equal( MediaEncodingSubtypes.H264, video.Subtype );
            Assert.Equal( (( uint ) Width, ( uint ) Height), (video.Width, video.Height) );
            Assert.Empty( clip.EmbeddedAudioTracks );
            Assert.InRange( clip.OriginalDuration.TotalMilliseconds, 500, 600 );
            var composition = new MediaComposition( );
            composition.Clips.Add( clip );

            var early = await DecodeFrameAsync( composition, TimeSpan.FromMilliseconds( 75 ), stop );
            var late = await DecodeFrameAsync( composition, TimeSpan.FromMilliseconds( 475 ), stop );
            AssertChannels( early, 12, red: true, green: false );
            AssertChannels( early, Height - 12, red: false, green: false );
            AssertChannels( late, 12, red: false, green: true );
        }
        finally
        {
            File.Delete( path );
        }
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
}
