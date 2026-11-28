using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Wayland;

internal static class PosixInterop
{
    private const string LibC = "libc";

    private const int PROT_READ = 0x1;

    private const int PROT_WRITE = 0x2;

    private const int MAP_SHARED = 0x01;

    private const int MAP_FAILED = -1;

    private const uint MFD_CLOEXEC = 0x0001;

    private const int EFD_CLOEXEC = 0x80000;

    private const short POLLIN = 0x001;

    private const short POLLOUT = 0x004;

    private const short POLLERR = 0x008;

    private const short POLLHUP = 0x010;

    private const short POLLNVAL = 0x020;

    internal static int CreateMemFd( string name, int size )
    {
        var fd = memfd_create( name, MFD_CLOEXEC );
        if ( fd < 0 )
        {
            throw new InvalidOperationException( $"memfd_create failed (errno {Marshal.GetLastPInvokeError( )})." );
        }

        if ( ftruncate( fd, size ) != 0 )
        {
            var err = Marshal.GetLastPInvokeError( );
            Close( fd );

            throw new InvalidOperationException( $"ftruncate failed (errno {err})." );
        }

        return fd;
    }

    internal static unsafe IntPtr Map( int fd, int length )
    {
        var ptr = mmap( IntPtr.Zero, ( UIntPtr ) length, PROT_READ | PROT_WRITE, MAP_SHARED, fd, IntPtr.Zero );
        if ( ptr == ( IntPtr ) MAP_FAILED )
        {
            throw new InvalidOperationException( $"mmap failed (errno {Marshal.GetLastPInvokeError( )})." );
        }

        return ptr;
    }

    internal static bool TryLock( IntPtr address, int length, out int error )
    {
        var result = mlock( address, ( UIntPtr ) length );
        if ( result == 0 )
        {
            error = 0;

            return true;
        }

        error = Marshal.GetLastPInvokeError( );

        return false;
    }

    internal static void Unlock( IntPtr address, int length )
    {
        if ( address == IntPtr.Zero )
        {
            return;
        }

        var result = munlock( address, ( UIntPtr ) length );
        if ( result != 0 )
        {
            throw new InvalidOperationException( $"munlock failed (errno {Marshal.GetLastPInvokeError( )})." );
        }
    }

    internal static void Unmap( IntPtr address, int length )
    {
        if ( address == IntPtr.Zero )
        {
            return;
        }

        var result = munmap( address, ( UIntPtr ) length );
        if ( result != 0 )
        {
            throw new InvalidOperationException( $"munmap failed (errno {Marshal.GetLastPInvokeError( )})." );
        }
    }

    internal static void Close( int fd )
    {
        if ( fd < 0 )
        {
            return;
        }

        // Linux releases the descriptor even on EINTR. Retrying could close a number another thread has already reused.
        if ( close( fd ) == -1 )
        {
            Debug.WriteLine( $"close failed (errno {Marshal.GetLastPInvokeError( )})." );
        }
    }

    internal static int CreateEventFd( )
    {
        var fd = eventfd( 0, EFD_CLOEXEC );

        return fd >= 0 ? fd : throw new InvalidOperationException( $"eventfd failed (errno {Marshal.GetLastPInvokeError( )})." );
    }

    internal static unsafe void SignalEventFd( int fd )
    {
        ulong value = 1;
        var result = write( fd, &value, ( UIntPtr ) sizeof( ulong ) );
        if ( result < 0 && Marshal.GetLastPInvokeError( ) != EAGAIN )
        {
            throw new InvalidOperationException( $"eventfd write failed (errno {Marshal.GetLastPInvokeError( )})." );
        }
    }

    internal static unsafe void DrainEventFd( int fd )
    {
        ulong value;
        var result = read( fd, &value, ( UIntPtr ) sizeof( ulong ) );
        if ( result < 0 && Marshal.GetLastPInvokeError( ) != EAGAIN )
        {
            throw new InvalidOperationException( $"eventfd read failed (errno {Marshal.GetLastPInvokeError( )})." );
        }
    }

    internal static unsafe PollResult Poll( int waylandFd, int wakeFd, bool waitForWaylandWritable, int timeoutMilliseconds = -1 )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan( timeoutMilliseconds, -1 );

        PollFd* descriptors = stackalloc PollFd[2];
        descriptors[0] = new PollFd( waylandFd, GetWaylandPollEvents( waitForWaylandWritable ), 0 );
        descriptors[1] = new PollFd( wakeFd, POLLIN, 0 );

        var currentTimeoutMilliseconds = timeoutMilliseconds;
        var startedTimestamp = timeoutMilliseconds >= 0 ? Stopwatch.GetTimestamp( ) : 0L;

        int result;
        while ( true )
        {
            result = poll( descriptors, 2, currentTimeoutMilliseconds );
            if ( result >= 0 || Marshal.GetLastPInvokeError( ) != EINTR )
            {
                break;
            }

            currentTimeoutMilliseconds = GetRemainingPollTimeoutMilliseconds(
                timeoutMilliseconds, startedTimestamp, Stopwatch.GetTimestamp( ), Stopwatch.Frequency );

            if ( currentTimeoutMilliseconds == 0 )
            {
                result = 0;
                descriptors[0].Revents = 0;
                descriptors[1].Revents = 0;

                break;
            }
        }

        if ( result < 0 )
        {
            throw new InvalidOperationException( $"poll failed (errno {Marshal.GetLastPInvokeError( )})." );
        }

        return Ready( descriptors );
    }

    /// <summary>
    /// Polls for the owner loop's <paramref name="wait"/>: in milliseconds as the other overload does, or to the nanosecond through
    /// <c>ppoll</c> when the wait is exact. A signal ends an exact wait as if nothing were ready, and the loop polls again.
    /// </summary>
    internal static unsafe PollResult Poll( int waylandFd, int wakeFd, bool waitForWaylandWritable, PollWait wait )
    {
        if ( wait.Nanoseconds is not { } nanoseconds )
        {
            return Poll( waylandFd, wakeFd, waitForWaylandWritable, wait.Milliseconds );
        }

        ArgumentOutOfRangeException.ThrowIfNegative( nanoseconds );

        PollFd* descriptors = stackalloc PollFd[2];
        descriptors[0] = new PollFd( waylandFd, GetWaylandPollEvents( waitForWaylandWritable ), 0 );
        descriptors[1] = new PollFd( wakeFd, POLLIN, 0 );
        var timeout = new Timespec( nanoseconds / NanosecondsPerSecond, nanoseconds % NanosecondsPerSecond );

        var result = ppoll( descriptors, 2, &timeout, null );
        var error = Marshal.GetLastPInvokeError( );
        if ( result < 0 && error == EINTR )
        {
            return default;
        }

        if ( result < 0 )
        {
            throw new InvalidOperationException( $"ppoll failed (errno {error})." );
        }

        return Ready( descriptors );
    }

    /// <summary>Which descriptors the poll found ready or failed.</summary>
    private static unsafe PollResult Ready( PollFd* descriptors ) =>
        new( (descriptors[0].Revents & POLLIN) != 0, (descriptors[0].Revents & POLLOUT) != 0,
            (descriptors[0].Revents & (POLLERR | POLLHUP | POLLNVAL)) != 0, (descriptors[1].Revents & POLLIN) != 0,
            (descriptors[1].Revents & (POLLERR | POLLHUP | POLLNVAL)) != 0 );

    internal static short GetWaylandPollEvents( bool waitForWritable ) => ( short ) (POLLIN | (waitForWritable ? POLLOUT : 0));

    internal static int GetRemainingPollTimeoutMilliseconds( int originalTimeoutMilliseconds, long startedTimestamp, long currentTimestamp,
        long timestampFrequency )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan( originalTimeoutMilliseconds, -1 );
        ArgumentOutOfRangeException.ThrowIfNegative( startedTimestamp );
        ArgumentOutOfRangeException.ThrowIfNegative( currentTimestamp );
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual( timestampFrequency, 0 );

        if ( originalTimeoutMilliseconds < 0 )
        {
            return -1;
        }

        if ( currentTimestamp <= startedTimestamp )
        {
            return originalTimeoutMilliseconds;
        }

        var elapsedMilliseconds = (currentTimestamp - startedTimestamp) * 1000d / timestampFrequency;
        var remainingMilliseconds = originalTimeoutMilliseconds - elapsedMilliseconds;

        return remainingMilliseconds <= 0d ? 0 : Math.Min( originalTimeoutMilliseconds, ( int ) Math.Ceiling( remainingMilliseconds ) );
    }

    internal static int GetPollFdSize( ) => Marshal.SizeOf<PollFd>( );

    private const int EINTR = 4;

    private const int EAGAIN = 11;

    private const long NanosecondsPerSecond = 1_000_000_000;

    /// <summary>A <c>struct timespec</c>.</summary>
    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct Timespec( long Seconds, long Nanoseconds );

    [StructLayout( LayoutKind.Sequential )]
    private struct PollFd
    {
        public PollFd( int fileDescriptor, short events, short revents )
        {
            FileDescriptor = fileDescriptor;
            Events = events;
            Revents = revents;
        }

        public int FileDescriptor;

        public short Events;

        public short Revents;
    }

    internal readonly record struct PollResult( bool WaylandReadable, bool WaylandWritable, bool WaylandFailed, bool WakeReadable, bool WakeFailed );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int memfd_create( [MarshalAs( UnmanagedType.LPStr )] string name, uint flags );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int ftruncate( int fd, long length );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern IntPtr mmap( IntPtr addr, UIntPtr length, int prot, int flags, int fd, IntPtr offset );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int munmap( IntPtr addr, UIntPtr length );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int mlock( IntPtr addr, UIntPtr len );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int munlock( IntPtr addr, UIntPtr len );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int close( int fd );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern int eventfd( uint initval, int flags );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern unsafe nint write( int fd, void* buffer, UIntPtr count );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern unsafe nint read( int fd, void* buffer, UIntPtr count );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern unsafe int poll( PollFd* fds, nuint count, int timeout );

    [DllImport( LibC, SetLastError = true, ExactSpelling = true )]
    private static extern unsafe int ppoll( PollFd* fds, nuint count, Timespec* timeout, void* signals );
}
