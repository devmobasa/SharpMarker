using System.Runtime.InteropServices;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// A child that another thread is starting holds a copy of every descriptor this process has open until it reaches exec, and a
/// <c>flock</c> lock belongs to the open file, not to one descriptor. A duplicated descriptor stands in for that copy here.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class NativeLockReleaseTests : IDisposable
{
    // F_DUPFD_CLOEXEC, so that a child started by another test never keeps the copy.
    private const int DuplicateCloseOnExec = 1030;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-lock-release-" );

    public void Dispose( ) => _root.Delete( true );

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ReleasingALockFreesItWhileAnotherCopyOfItsDescriptorIsStillOpen( )
    {
        var path = Path.Combine( _root.FullName, "held.lock" );
        var lease = NativeFiles.TryLock( path );
        Assert.NotNull( lease );
        var copy = Duplicate( DescriptorOf( path ) );
        try
        {
            lease.Dispose( );

            Assert.False( NativeFiles.IsLocked( path ) );
            Assert.Equal( 0, ReadWithoutWaiting( path ) );
        }
        finally
        {
            Assert.Equal( 0, Close( copy ) );
        }
    }

    [Fact]
    public void ReleasingALockTwiceLeavesALaterHolderAlone( )
    {
        var path = Path.Combine( _root.FullName, "twice.lock" );
        var lease = NativeFiles.TryLock( path );
        Assert.NotNull( lease );
        lease.Dispose( );
        using var next = NativeFiles.TryLock( path );
        Assert.NotNull( next );

        lease.Dispose( );

        Assert.True( NativeFiles.IsLocked( path ) );
    }

    /// <summary>What a reader of the lock file sees: .NET takes a shared lock to read, so a held exclusive lock refuses it.</summary>
    private static int ReadWithoutWaiting( string path ) => File
        .ReadAllBytes( path ).Length;

    private static int DescriptorOf( string path ) => Directory
        .GetFiles( "/proc/self/fd" )
        .Where( link => new FileInfo( link ).LinkTarget == path )
        .Select( link => int.Parse( Path.GetFileName( link ), System.Globalization.CultureInfo.InvariantCulture ) )
        .Single( );

    private static int Duplicate( int descriptor )
    {
        var copy = Fcntl( descriptor, DuplicateCloseOnExec, 0 );
        Assert.True( copy >= 0, $"F_DUPFD_CLOEXEC failed: {Marshal.GetLastPInvokeError( )}" );

        return copy;
    }

    [DllImport( "libc", EntryPoint = "fcntl", SetLastError = true )]
    private static extern int Fcntl( int descriptor, int command, int argument );

    [DllImport( "libc", EntryPoint = "close", SetLastError = true )]
    private static extern int Close( int descriptor );
}
