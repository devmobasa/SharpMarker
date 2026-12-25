using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Foundation;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

[SupportedOSPlatform( OsPlatformNames.MacOsCaptureMinimum )]

public sealed partial class NativeRecordingTests
{
    private static void RequireEncoder( )
    {
        var device = CreateMetalDevice( );
        if ( device == 0 )
        {
            Assert.Skip( "The native Metal device probe returned null; run AVAssetWriter fidelity outside this sandbox." );
        }

        Release( device );
        var status = CreateEncoder( 0, Width, Height, Avc, 0, 0, 0, 0, 0, out var encoder );
        if ( status == 0 && encoder != 0 )
        {
            status = PrepareEncoder( encoder );
        }

        if ( encoder != 0 )
        {
            InvalidateEncoder( encoder );
            Release( encoder );
        }

        if ( status == EncoderMissing || encoder == 0 )
        {
            Assert.Skip( $"VideoToolbox supplied no encoder session (status {status}); run native recording fidelity outside this sandbox." );
        }

        Assert.Equal( 0, status );
    }

    [Fact]
    public async Task FinishedNativeVideoCanBeRemuxedWithoutDesktopAccess( )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            return;
        }

        RequireEncoder( );
        using var files = new PreviewTemporaryDirectory( );
        var source = files.File( "take.mp4" );
        await Task.Run( async ( ) =>
        {
            using var writer = new MacScreenCaptureBackend.RecordingWriter( source, Width, Height );
            Assert.False( writer.Append( 0 ) );
            await WriteFrames( writer );
            await writer.FinishAsync( );
        }, TestContext.Current.CancellationToken );
        var output = files.File( "finished.mp4" );
        await new MacScreenCaptureBackend( ).RemuxAsync( source, output, new PreviewRecordingFiles( ), TestContext.Current.CancellationToken );
        Assert.True( new FileInfo( output ).Length > 0 );
    }

    [Fact]
    public async Task UnfinishedNativeFragmentsCanBeRecoveredBeforeWriterFinalization( )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            return;
        }

        RequireEncoder( );
        using var files = new PreviewTemporaryDirectory( );
        var source = files.File( "live.mp4" );
        var interrupted = files.File( "interrupted.mp4" );
        await Task.Run( async ( ) =>
        {
            using var writer = new MacScreenCaptureBackend.RecordingWriter( source, Width, Height );
            await WriteFrames( writer );
            await WaitForFragment( source );
            File.Copy( source, interrupted );
            Assert.True( HasFragment( interrupted ) );
            // The recovery input is a snapshot of an open writer. It has never received finishWriting.
            await new MacScreenCaptureBackend( ).RemuxAsync( interrupted, files.File( "recovered.mp4" ),
                new PreviewRecordingFiles( ), TestContext.Current.CancellationToken );
            await writer.FinishAsync( );
        }, TestContext.Current.CancellationToken );
        Assert.True( new FileInfo( files.File( "recovered.mp4" ) ).Length > 0 );
    }

    [Fact]
    public async Task InvalidNativeRecoveryAndPrecancelledWorkFailWithoutCapture( )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            return;
        }

        using var files = new PreviewTemporaryDirectory( );
        var source = files.File( "broken.mp4" );
        File.WriteAllText( source, "not media" );
        var backend = new MacScreenCaptureBackend( );
        await Assert.ThrowsAsync<IOException>( ( ) =>
            backend.RemuxAsync( source, files.File( "bad.mp4" ), new PreviewRecordingFiles( ), TestContext.Current.CancellationToken ) );
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) =>
            backend.RemuxAsync( source, files.File( "cancelled.mp4" ), new PreviewRecordingFiles( ), stop.Token ) );
        Assert.False( File.Exists( files.File( "cancelled.mp4" ) ) );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 100 )]
    public async Task NativeRecoveryReadsKnownFragmentsIncludingAnInterruptedTail( int missingBytes )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            return;
        }

        using var files = new PreviewTemporaryDirectory( );
        var fixture = Path.Combine( AppContext.BaseDirectory, "Fixtures", "recording-fragments.mp4" );
        var bytes = File.ReadAllBytes( fixture );
        var source = files.File( "interrupted.mp4" );
        File.WriteAllBytes( source, bytes[..(bytes.Length - missingBytes)] );
        await new MacScreenCaptureBackend( ).RemuxAsync( source, files.File( "recovered.mp4" ),
            new PreviewRecordingFiles( ), TestContext.Current.CancellationToken );
        Assert.True( new FileInfo( files.File( "recovered.mp4" ) ).Length > 0 );
    }

    [Fact]
    public async Task NativeRecoveryReadsEarlierFragmentsWhenTheFinalMediaPayloadIsIncomplete( )
    {
        if ( !MacCaptureSupport.IsSupported )
        {
            return;
        }

        using var files = new PreviewTemporaryDirectory( );
        var fixture = Path.Combine( AppContext.BaseDirectory, "Fixtures", "recording-fragments.mp4" );
        var bytes = File.ReadAllBytes( fixture );
        var interrupted = IncompleteMediaFragment( bytes );
        var source = files.File( "interrupted.mp4" );
        File.WriteAllBytes( source, interrupted );
        await new MacScreenCaptureBackend( ).RemuxAsync( source, files.File( "recovered.mp4" ),
            new PreviewRecordingFiles( ), TestContext.Current.CancellationToken );
        Assert.True( new FileInfo( files.File( "recovered.mp4" ) ).Length > 0 );
    }

    private static byte[] IncompleteMediaFragment( byte[] bytes )
    {
        var marker = bytes.AsSpan( ).LastIndexOf( "mdat"u8 );
        Assert.True( marker >= sizeof( uint ) );
        var size = BinaryPrimitives.ReadUInt32BigEndian( bytes.AsSpan( marker - sizeof( uint ) ) );
        var payload = checked(( int ) size - MediaBoxHeaderBytes);
        var cut = marker + sizeof( uint ) + payload / 2;

        return bytes[..cut];
    }

    private static async Task WriteFrames( MacScreenCaptureBackend.RecordingWriter writer )
    {
        for ( var frame = 0; frame < Frames; frame++ )
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( ReadyTimeoutSeconds ) );
            while ( !writer.CanAcceptFrame )
            {
                await Task.Delay( PollMilliseconds, deadline.Token );
            }

            var sample = Sample( frame );
            try
            {
                Assert.True( writer.Append( sample ) );
            }
            finally
            {
                Release( sample );
            }
        }
    }

    private static async Task WaitForFragment( string path )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( ReadyTimeoutSeconds ) );
        while ( !HasFragment( path ) )
        {
            await Task.Delay( PollMilliseconds, deadline.Token );
        }
    }

    private static bool HasFragment( string path ) => File.Exists( path ) && File.ReadAllBytes( path ).AsSpan( ).IndexOf( "moof"u8 ) >= 0;

    private static unsafe nint Sample( int index )
    {
        Assert.Equal( 0, CreatePixel( 0, Width, Height, Bgra, 0, out var pixel ) );
        nint format = 0;
        try
        {
            Assert.Equal( 0, LockPixel( pixel, 0 ) );
            var stride = RowBytes( pixel );
            var bytes = new Span<byte>( ( void* ) PixelAddress( pixel ), checked(( int ) stride * Height) );
            bytes.Fill( byte.MaxValue );
            Assert.Equal( 0, UnlockPixel( pixel, 0 ) );
            Assert.Equal( 0, CreateFormat( 0, pixel, out format ) );
            var timing = new Timing( new( 1, FrameRate ), new( index, FrameRate ), default );
            Assert.Equal( 0, CreateSample( 0, pixel, format, in timing, out var sample ) );

            return sample;
        }
        finally
        {
            if ( format != 0 )
            {
                Release( format );
            }

            Release( pixel );
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct MediaTime( long Value, int Scale, uint Flags = 1, long Epoch = 0 );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct Timing( MediaTime Duration, MediaTime Presentation, MediaTime Decode );

    private const string Video = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";

    private const string Media = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";

    private const string Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const string VideoToolbox = "/System/Library/Frameworks/VideoToolbox.framework/VideoToolbox";

    private const uint Avc = 0x61766331;

    private const int EncoderMissing = -12908;

    private const int MediaBoxHeaderBytes = 8;

    private const int Width = 64;

    private const int Height = 64;

    private const int Frames = 150;

    private const int FrameRate = 30;

    private const uint Bgra = 0x42475241;

    private const int ReadyTimeoutSeconds = 10;

    private const int PollMilliseconds = 10;

    [LibraryImport( Video, EntryPoint = "CVPixelBufferCreate" )]
    private static partial int CreatePixel( nint allocator, nint width, nint height, uint format, nint attributes, out nint pixel );

    [LibraryImport( Video, EntryPoint = "CVPixelBufferLockBaseAddress" )]
    private static partial int LockPixel( nint pixel, ulong flags );

    [LibraryImport( Video, EntryPoint = "CVPixelBufferUnlockBaseAddress" )]
    private static partial int UnlockPixel( nint pixel, ulong flags );

    [LibraryImport( Video, EntryPoint = "CVPixelBufferGetBytesPerRow" )]
    private static partial nint RowBytes( nint pixel );

    [LibraryImport( Video, EntryPoint = "CVPixelBufferGetBaseAddress" )]
    private static partial nint PixelAddress( nint pixel );

    [LibraryImport( Media, EntryPoint = "CMVideoFormatDescriptionCreateForImageBuffer" )]
    private static partial int CreateFormat( nint allocator, nint pixel, out nint format );

    [LibraryImport( Media, EntryPoint = "CMSampleBufferCreateReadyWithImageBuffer" )]
    private static partial int CreateSample( nint allocator, nint pixel, nint format, in Timing timing, out nint sample );

    [LibraryImport( Foundation, EntryPoint = "CFRelease" )]
    private static partial void Release( nint value );

    [LibraryImport( VideoToolbox, EntryPoint = "VTCompressionSessionCreate" )]
    private static partial int CreateEncoder( nint allocator, int width, int height, uint codec, nint specification, nint attributes,
        nint compressedAllocator, nint callback, nint context, out nint encoder );

    [LibraryImport( VideoToolbox, EntryPoint = "VTCompressionSessionPrepareToEncodeFrames" )]
    private static partial int PrepareEncoder( nint encoder );

    [LibraryImport( VideoToolbox, EntryPoint = "VTCompressionSessionInvalidate" )]
    private static partial void InvalidateEncoder( nint encoder );

    [LibraryImport( "/System/Library/Frameworks/Metal.framework/Metal", EntryPoint = "MTLCreateSystemDefaultDevice" )]
    private static partial nint CreateMetalDevice( );
}
