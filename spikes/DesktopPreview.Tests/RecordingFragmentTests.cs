using System.Buffers.Binary;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RecordingFragmentTests
{
    [Fact]
    public void CompletedFragmentsNeedNoCopy( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var bytes = CompleteMovie( );
        var path = files.File( "take.mp4" );
        File.WriteAllBytes( path, bytes );

        Assert.Null( new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, TestContext.Current.CancellationToken ) );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Single( Directory.GetFiles( files.Root ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PartialPayloadDropsItsEntireFragmentAndKeepsTheSource( bool unbounded )
    {
        using var files = new PreviewTemporaryDirectory( );
        var earlier = CompleteMovie( );
        var media = Box( "mdat", [1, 2, 3, 4] );
        if ( unbounded )
        {
            BinaryPrimitives.WriteUInt32BigEndian( media, 0 );
        }

        var interrupted = earlier.Concat( Box( "moof", [] ) ).Concat( media[..^1] ).ToArray( );
        var path = files.File( "take.mp4" );
        File.WriteAllBytes( path, interrupted );
        var copy = new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, TestContext.Current.CancellationToken );

        Assert.NotNull( copy );
        Assert.Equal( earlier, File.ReadAllBytes( copy ) );
        Assert.Equal( interrupted, File.ReadAllBytes( path ) );
    }

    [Fact]
    public void ExtendedSizeFragmentSurvivesAnInterruptedIndex( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var extended = new byte[ExtendedHeaderBytes + 1];
        BinaryPrimitives.WriteUInt32BigEndian( extended, 1 );
        "mdat"u8.CopyTo( extended.AsSpan( sizeof( uint ) ) );
        BinaryPrimitives.WriteUInt64BigEndian( extended.AsSpan( HeaderBytes ), checked(( ulong ) extended.Length) );
        var complete = Box( "ftyp", [] ).Concat( Box( "moov", [] ) ).Concat( Box( "moof", [] ) ).Concat( extended ).ToArray( );
        var path = files.File( "take.mp4" );
        File.WriteAllBytes( path, complete.Concat( Box( "mfra", [1, 2] )[..^1] ).ToArray( ) );
        var copy = new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, TestContext.Current.CancellationToken );

        Assert.NotNull( copy );
        Assert.Equal( complete, File.ReadAllBytes( copy ) );
    }

    [Fact]
    public void IncompleteFirstFragmentAndInvalidHeadersRemainForExplicitDiscard( )
    {
        using var files = new PreviewTemporaryDirectory( );
        var bytes = CompleteMovie( )[..^1];
        var path = files.File( "take.mp4" );
        File.WriteAllBytes( path, bytes );
        Assert.Throws<IOException>( ( ) => new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, TestContext.Current.CancellationToken ) );
        Assert.Equal( bytes, File.ReadAllBytes( path ) );
        Assert.Single( Directory.GetFiles( files.Root ) );

        File.WriteAllBytes( path, [0, 0, 0, 2, 0, 0, 0, 0] );
        Assert.Throws<IOException>( ( ) => new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, TestContext.Current.CancellationToken ) );
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        Assert.ThrowsAny<OperationCanceledException>( ( ) => new PreviewRecordingFiles( ).PrepareRecoveryCopy( path, stop.Token ) );
    }

    private static byte[] CompleteMovie( ) => Box( "ftyp", [] )
        .Concat( Box( "moov", [] ) )
        .Concat( Box( "moof", [] ) )
        .Concat( Box( "mdat", [1, 2] ) )
        .ToArray( );

    private static byte[] Box( string type, byte[] payload )
    {
        var bytes = new byte[HeaderBytes + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian( bytes, checked(( uint ) bytes.Length) );
        System.Text.Encoding.ASCII.GetBytes( type ).CopyTo( bytes, sizeof( uint ) );
        payload.CopyTo( bytes, HeaderBytes );

        return bytes;
    }

    private const int HeaderBytes = 8;

    private const int ExtendedHeaderBytes = 16;
}
