using System.Runtime.ExceptionServices;
using System.Runtime.Versioning;
using SharpMarker.Domain;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage.Streams;

namespace SharpMarker.WindowsProof;

internal readonly record struct WindowsVideoFrame( TimeSpan Timestamp, RasterPixels Pixels );

internal readonly record struct WindowsVideoFormat( int Width, int Height, uint FramesPerSecond, uint Bitrate );

/// <summary>A finite, video-only encode into a caller-owned empty scratch stream. Source timestamps and the end use the same clock.</summary>
[SupportedOSPlatform( "windows10.0.19041" )]
internal static class WindowsVideoEncoder
{
    /// <summary>
    /// The input is packed top-down BGRA and remains valid until the encode completes. Windows can resample to the output frame rate.
    /// A failed or cancelled encode may leave incomplete bytes in the scratch stream.
    /// </summary>
    internal static Task EncodeAsync( IRandomAccessStream scratch, WindowsVideoFormat format, IReadOnlyList<WindowsVideoFrame> source,
        TimeSpan end, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var frames = source.ToArray( );
        Validate( format, frames, end );

        return Task.Run( ( ) => EncodeCoreAsync( scratch, format, frames, end, stop ), stop );
    }

    private static async Task EncodeCoreAsync( IRandomAccessStream scratch, WindowsVideoFormat format, WindowsVideoFrame[] frames,
        TimeSpan end, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !scratch.CanWrite || scratch.Size != 0 || scratch.Position != 0 )
        {
            throw new ArgumentException( "The encoder needs a writable, empty scratch stream at its beginning.", nameof( scratch ) );
        }

        var input = VideoEncodingProperties.CreateUncompressed( MediaEncodingSubtypes.Bgra8, ( uint ) format.Width, ( uint ) format.Height );
        // CPU video buffers otherwise default to bottom-up rows for this RGB media type.
        input.Properties[DefaultStride] = ( uint ) (format.Width * BytesPerPixel);
        SetFrameRate( input, format.FramesPerSecond );
        var source = new MediaStreamSource( new VideoStreamDescriptor( input ) )
        {
            BufferTime = TimeSpan.Zero,
            Duration = end - frames[0].Timestamp
        };
        var samples = new Samples( frames, end, stop );
        source.Starting += Start;
        source.SampleRequested += samples.Requested;
        try
        {
            var transcoder = new MediaTranscoder { HardwareAccelerationEnabled = false };
            var result = await transcoder.PrepareMediaStreamSourceTranscodeAsync( source, scratch, Profile( format ) )
                .AsTask( stop ).ConfigureAwait( false );
            if ( !result.CanTranscode )
            {
                throw new InvalidOperationException( $"Windows could not prepare H.264 MP4 encoding ({result.FailureReason})." );
            }

            await result.TranscodeAsync( ).AsTask( stop ).ConfigureAwait( false );
        }
        catch
        {
            samples.ThrowIfFailed( );

            throw;
        }
        finally
        {
            source.SampleRequested -= samples.Requested;
            source.Starting -= Start;
        }

        samples.ThrowIfFailed( );
        stop.ThrowIfCancellationRequested( );
        if ( !samples.ReadAll || scratch.Size == 0 )
        {
            throw new InvalidOperationException( "Windows did not encode the complete input into an MP4." );
        }
    }

    private static void Start( MediaStreamSource sender, MediaStreamSourceStartingEventArgs args ) =>
        args.Request.SetActualStartPosition( TimeSpan.Zero );

    private static MediaEncodingProfile Profile( WindowsVideoFormat format )
    {
        var profile = MediaEncodingProfile.CreateMp4( VideoEncodingQuality.Auto );
        profile.Audio = null;
        profile.Video.Subtype = MediaEncodingSubtypes.H264;
        profile.Video.Width = ( uint ) format.Width;
        profile.Video.Height = ( uint ) format.Height;
        profile.Video.Bitrate = format.Bitrate;
        SetFrameRate( profile.Video, format.FramesPerSecond );

        return profile;
    }

    private static void SetFrameRate( VideoEncodingProperties video, uint rate )
    {
        video.FrameRate.Numerator = rate;
        video.FrameRate.Denominator = 1;
    }

    internal static void ValidateFormat( WindowsVideoFormat format )
    {
        var (width, height, rate, bitrate) = format;
        if ( !WindowsCapturePixels.ValidContent( width, height, uint.MaxValue, uint.MaxValue ) ||
             (width & 1) != 0 || (height & 1) != 0 || rate == 0 || bitrate == 0 )
        {
            throw new ArgumentException( "Use positive even dimensions, a frame rate and a bitrate for H.264 video.", nameof( format ) );
        }
    }

    private static void Validate( WindowsVideoFormat format, WindowsVideoFrame[] frames, TimeSpan end )
    {
        ValidateFormat( format );
        var (width, height, _, _) = format;
        if ( frames.Length == 0 || frames[0].Timestamp < TimeSpan.Zero || end <= frames[^1].Timestamp )
        {
            throw new ArgumentException( "Supply at least one frame with nonnegative timestamps and an end after the last frame.", nameof( frames ) );
        }

        var length = checked(width * height * BytesPerPixel);
        var previous = TimeSpan.MinValue;
        foreach ( var (time, pixels) in frames )
        {
            if ( time <= previous || pixels.Width != width || pixels.Height != height || pixels.Bgra.Length != length )
            {
                throw new ArgumentException( "Frames need strictly increasing timestamps and packed BGRA pixels of the requested size.", nameof( frames ) );
            }

            previous = time;
        }
    }

    // MF_MT_DEFAULT_STRIDE from mfapi.h, stored as a signed byte stride in a UINT32 attribute.
    private static readonly Guid DefaultStride = new( "644b4e48-1e02-4516-b0eb-c01ca9d49ac6" );

    private const int BytesPerPixel = 4;

    private sealed class Samples( WindowsVideoFrame[] frames, TimeSpan end, CancellationToken stop )
    {
        private readonly TimeSpan _origin = frames[0].Timestamp;

        private int _next = -1;

        private ExceptionDispatchInfo? _failure;

        internal bool ReadAll => Volatile.Read( ref _next ) >= frames.Length - 1;

        internal void Requested( MediaStreamSource source, MediaStreamSourceSampleRequestedEventArgs args )
        {
            var index = Interlocked.Increment( ref _next );
            if ( index >= frames.Length || stop.IsCancellationRequested )
            {
                return;
            }

            try
            {
                var (timestamp, pixels) = frames[index];
                var next = index + 1 < frames.Length ? frames[index + 1].Timestamp : end;
                using var writer = new DataWriter( );
                writer.WriteBytes( pixels.Bgra.ToArray( ) );
                var sample = MediaStreamSample.CreateFromBuffer( writer.DetachBuffer( ), timestamp - _origin );
                sample.Duration = next - timestamp;
                args.Request.Sample = sample;
            }
            catch ( Exception error ) when ( error is not OutOfMemoryException )
            {
                Interlocked.CompareExchange( ref _failure, ExceptionDispatchInfo.Capture( error ), null );
                source.NotifyError( MediaStreamSourceErrorStatus.Other );
            }
        }

        internal void ThrowIfFailed( ) => Volatile.Read( ref _failure )?.Throw( );
    }
}
