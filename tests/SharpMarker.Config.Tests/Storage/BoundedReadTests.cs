using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>Bounded reads admit the opened descriptor's size, allocate one buffer and never read more than the limit plus one byte.</summary>
public sealed class BoundedReadTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-bounded-read-" ).FullName;

    public static TheoryData<string, long> Limits => new( )
    {
        { "session root", StorageLimits.SessionRootBytes },
        { "config.json", StorageLimits.ConfigBytes },
        { "ui.json", StorageLimits.UiPreferencesBytes },
        { "styles.json", StorageLimits.StyleLibraryBytes },
        { "journal", StorageLimits.JournalBytes }
    };

    [Theory]
    [MemberData( nameof( Limits ) )]
    public void ASparseFileOneByteOverItsLimitIsRefusedBeforeAnyBufferExists( string file, long limit )
    {
        var path = Sparse( file, limit + 1 );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var refused = Assert.Throws<FileTooLargeException>( ( ) => NativeFiles.ReadRegular( path, limit ) );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( limit, refused.Limit );
        Assert.Equal( path, refused.FilePath );

        // Far below even the smallest limit: the refusal comes from the descriptor size, not from reading.
        Assert.InRange( allocated, 0, 64 * 1024 );
        Assert.Equal( limit + 1, new FileInfo( path ).Length );
    }

    [Fact]
    public void AFileExactlyAtItsLimitIsReadIntoOneBuffer( )
    {
        const long Limit = StorageLimits.JournalBytes;
        var content = new byte[Limit];
        new Random( 7 ).NextBytes( content );
        var path = Path.Combine( _root, "exact" );
        File.WriteAllBytes( path, content );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var read = NativeFiles.ReadRegular( path, Limit );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( content, read );

        // One buffer of the file's size. A growing stream copied into a second array would need about three times as much.
        Assert.InRange( allocated, Limit, Limit + 64 * 1024 );
    }

    [Fact]
    public void AnEmptyFileIsReadAsNoBytes( )
    {
        var path = Path.Combine( _root, "empty" );
        File.WriteAllBytes( path, [] );

        Assert.Empty( NativeFiles.ReadRegular( path, StorageLimits.JournalBytes ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void FailedDescriptorReadsReportTheNativeErrorAndOpenedPath( )
    {
        var path = Path.Combine( _root, "write-only" );
        using var stream = new FileStream( path, FileMode.CreateNew, FileAccess.Write );
        var buffer = new byte[1];

        var refused = Assert.Throws<IOException>( ( ) => NativeFiles.ReadAt( stream.SafeFileHandle, buffer, 0 ) );

        Assert.Equal( OperatingSystem.IsWindows( ) ? 5 : 9, refused.HResult & 0xffff );
        Assert.Contains( path, refused.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void AFileThatGrowsPastItsLimitDuringTheReadIsRefused( )
    {
        const long Limit = 64 * 1024;
        var path = Path.Combine( _root, "growing" );
        File.WriteAllBytes( path, new byte[Limit - 8] );
        using var handle = NativeFiles.OpenRegular( path );
        var admitted = NativeFiles.AdmitRegular( handle, path, Limit );

        // Another writer appends after the size check. The read stops one byte past the admitted size.
        Append( path, 64 );

        Assert.Throws<FileTooLargeException>( ( ) => NativeFiles.ReadAdmitted( handle, path, admitted, Limit ) );
    }

    [Fact]
    public void AFileThatChangesSizeWithinItsLimitDuringTheReadIsRefused( )
    {
        const long Limit = 64 * 1024;
        var grown = Path.Combine( _root, "grown" );
        File.WriteAllBytes( grown, new byte[1024] );
        using var growing = NativeFiles.OpenRegular( grown );
        var admittedGrowth = NativeFiles.AdmitRegular( growing, grown, Limit );
        Append( grown, 1 );

        var shrunk = Path.Combine( _root, "shrunk" );
        File.WriteAllBytes( shrunk, new byte[1024] );
        using var shrinking = NativeFiles.OpenRegular( shrunk );
        var admittedShrink = NativeFiles.AdmitRegular( shrinking, shrunk, Limit );
        using ( var truncate = new FileStream( shrunk, FileMode.Open, FileAccess.Write ) )
        {
            truncate.SetLength( 512 );
        }

        var growth = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.ReadAdmitted( growing, grown, admittedGrowth, Limit ) );
        var shrink = Assert.ThrowsAny<IOException>( ( ) => NativeFiles.ReadAdmitted( shrinking, shrunk, admittedShrink, Limit ) );
        Assert.IsNotType<FileTooLargeException>( growth );
        Assert.IsNotType<FileTooLargeException>( shrink );
    }

    private string Sparse( string name, long length )
    {
        var path = Path.Combine( _root, name );
        using var stream = new FileStream( path, FileMode.CreateNew, FileAccess.Write );
        stream.SetLength( length );

        return path;
    }

    private static void Append( string path, int count )
    {
        using var stream = new FileStream( path, FileMode.Append, FileAccess.Write );
        stream.Write( new byte[count] );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
