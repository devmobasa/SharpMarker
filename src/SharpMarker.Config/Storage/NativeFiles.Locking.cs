using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Foundation;

namespace SharpMarker.Config.Storage;

public static partial class NativeFiles
{
    public static IDisposable? TryLock( string path ) => TryLock( path, null, FileOperations.Durable.LockRetryBudget );

    /// <summary>Attempts the exclusive lock that <see cref="TryLock(string)"/> takes, creating a missing file, once without waiting for its owner.</summary>
    public static IDisposable? TryLockOnce( string path ) => LockOnce( path );

    /// <summary>Attempts an exclusive lock without creating a missing file or waiting for its owner.</summary>
    public static IDisposable? TryLockExistingWindows( string path )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            throw new PlatformNotSupportedException( );
        }

        return WindowsStorage.TryLock( path, create: false );
    }

    /// <summary>Observes a failed exclusive acquisition before retrying; a callback's elapsed time counts against the retry budget.</summary>
    internal static IDisposable? TryLock( string path, Action? waiting, TimeSpan retryBudget )
    {
        // Children briefly inherit descriptors between fork and exec, even with O_CLOEXEC.
        // This is a bounded I/O retry budget, not a model deadline or animation clock.
        var clock = System.Diagnostics.Stopwatch.StartNew( );
        while ( clock.Elapsed < retryBudget )
        {
            var lease = LockOnce( path );
            if ( lease is not null )
            {
                return lease;
            }

            waiting?.Invoke( );
            Thread.Sleep( 15 );
        }

        return null;
    }

    private static IDisposable? LockOnce( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsStorage.TryLock( path, create: true );
        }

        if ( Exists( path ) && !IsRegularFile( path ) )
        {
            throw new IOException( "Lock path is not a regular file." );
        }

        var createFlag = OperatingSystem.IsMacOS( ) ? DarwinOpen.Create : LinuxOpen.Create;
        var handle = OpenHandle( path, 2 | createFlag, 0x180 ); // O_RDWR | O_CREAT, 0600.
        using var guard = new FailureGuard<SafeFileHandle>( handle );
        if ( !SameFile( path, handle ) )
        {
            throw new IOException( "Lock path changed." );
        }

        if ( Flock( ( int ) handle.DangerousGetHandle( ), 2 | 4 ) == 0 )
        {
            var lease = new LockLease( handle ); // LOCK_EX | LOCK_NB.
            guard.Keep( );

            return lease;
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( !IsLockContention( error ) )
        {
            throw new IOException( "Cannot lock storage file.", error );
        }

        // Another holder has it: the guard closes the handle.
        return null;
    }

    /// <summary>
    /// Reports whether another descriptor holds the exclusive lock that <see cref="TryLock"/> takes.
    /// It never creates the lock file. The shared probe is released before returning, and a starting holder's lock retry absorbs it.
    /// </summary>
    public static bool IsLocked( string path )
    {
        if ( !IsRegularFile( path ) )
        {
            return false;
        }

        if ( OperatingSystem.IsWindows( ) )
        {
            using var lease = WindowsStorage.TryLock( path, create: false );

            return lease is null;
        }

        using var handle = OpenHandle( path, 0 ); // O_RDONLY.

        // LOCK_SH | LOCK_NB succeeds only without an exclusive holder. LOCK_UN releases it at once, as for a lease.
        if ( Flock( ( int ) handle.DangerousGetHandle( ), 1 | 4 ) == 0 )
        {
            Unlock( handle );

            return false;
        }

        var error = Marshal.GetLastPInvokeError( );
        if ( !IsLockContention( error ) )
        {
            throw new IOException( "Cannot inspect storage lock.", error );
        }

        return true;
    }

    /// <summary>
    /// Releases with LOCK_UN before closing. A lock belongs to the open file, and a child that another thread is starting keeps its
    /// own copy of the descriptor until exec, so closing alone could leave the lock held for that long.
    /// </summary>
    private static void Unlock( SafeFileHandle handle ) => Flock( ( int ) handle.DangerousGetHandle( ), 8 ); // LOCK_UN; closing still releases.

    private sealed class LockLease( SafeFileHandle handle ) : IDisposable
    {
        private int _released;

        public void Dispose( )
        {
            // Only the first release unlocks: a closed descriptor's number may already belong to a later holder.
            if ( Interlocked.Exchange( ref _released, 1 ) == 0 )
            {
                Unlock( handle );
                handle.Dispose( );
            }
        }
    }
}
