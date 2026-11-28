using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// A pidfd binds a signal to one process even if its numeric PID is reused. The raw system calls avoid the glibc 2.36
/// wrappers. A kernel without pidfd falls back to rechecking the PID's start time, group and session immediately before
/// the signal.
/// </summary>
internal static partial class ProcessSignal
{
    // Both x86_64 and arm64 use the shared system call numbers from Linux 5.1 and 5.3.
    private const long PidfdSendSignal = 424;

    private const long PidfdOpen = 434;

    private const int NotPermitted = 1;

    private const int NoSuchProcess = 3;

    private const int NotImplemented = 38;

    internal sealed class Handle : SafeHandleMinusOneIsInvalid
    {
        internal Handle( int descriptor, int pid, ProcessIdentity? recheck ) : base( true )
        {
            SetHandle( descriptor );
            Pid = pid;
            Recheck = recheck;
        }

        internal int Pid { get; }

        /// <summary>The identity to confirm before a numeric signal when the kernel has no pidfd.</summary>
        internal ProcessIdentity? Recheck { get; }

        /// <summary>The process had already exited when it was bound.</summary>
        internal bool Exited => IsInvalid && Recheck is null;

        protected override bool ReleaseHandle( ) => ProcessSignal.Close( ( int ) handle ) == 0;
    }

    /// <summary>Bind a process this tool started; a fallback rechecks the start time read now.</summary>
    internal static Handle Open( int pid ) => Open( pid, expected: null );

    /// <summary>Bind a discovered process; a fallback rechecks the identity recorded at discovery.</summary>
    internal static Handle Open( ProcessIdentity expected ) => Open( expected.Pid, expected );

    private static Handle Open( int pid, ProcessIdentity? expected )
    {
        if ( DescriptorsAvailable )
        {
            var descriptor = OpenDescriptor( PidfdOpen, pid, 0 );
            if ( descriptor >= 0 )
            {
                return new( ( int ) descriptor, pid, null );
            }

            var error = Marshal.GetLastPInvokeError( );
            if ( error == NoSuchProcess )
            {
                return new( -1, pid, null );
            }

            // ENOSYS means an older kernel; EPERM can only come from a seccomp filter, because pidfd_open has no permission check.
            if ( error is not (NotImplemented or NotPermitted) )
            {
                throw new IOException( "Cannot bind the process for a safe signal.", error );
            }
        }

        var identity = expected ?? new ProcReader( ).Identity( pid );

        return new( -1, pid, identity );
    }

    internal static void Terminate( Handle descriptor ) => Signal( descriptor, 15 );

    internal static void Signal( Handle descriptor, int signal )
    {
        if ( descriptor.Recheck is { } identity )
        {
            SignalRechecked( identity, signal, new ProcReader( ) );

            return;
        }

        if ( descriptor.IsInvalid )
        {
            return;
        }

        if ( SendSignal( PidfdSendSignal, descriptor, signal, 0, 0 ) != 0 && Marshal.GetLastPInvokeError( ) != NoSuchProcess )
        {
            throw new IOException( $"Cannot send signal {signal} to process {descriptor.Pid}.", Marshal.GetLastPInvokeError( ) );
        }
    }

    /// <summary>The fallback signals a numeric PID only while it still names the identity recorded earlier.</summary>
    internal static bool SignalRechecked( ProcessIdentity identity, int signal, ProcReader reader )
    {
        var current = reader.Identity( identity.Pid );
        if ( current is null or { State: 'Z' or 'X' } ||
             current.Started != identity.Started ||
             current.Group != identity.Group ||
             current.Session != identity.Session )
        {
            return false;
        }

        if ( Kill( identity.Pid, signal ) != 0 )
        {
            var error = Marshal.GetLastPInvokeError( );
            if ( error == NoSuchProcess )
            {
                return false;
            }

            throw new IOException( $"Cannot send signal {signal} to process {identity.Pid}.", error );
        }

        return true;
    }

    private static bool DescriptorsAvailable => RuntimeInformation.ProcessArchitecture is Architecture.X64 or Architecture.Arm64;

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Syscall, SetLastError = true )]
    private static partial long OpenDescriptor( long number, long pid, long flags );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Syscall, SetLastError = true )]
    private static partial long SendSignal( long number, Handle descriptor, long signal, long information, long flags );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = NativeNames.Kill, SetLastError = true )]
    private static partial int Kill( int pid, int signal );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Close )]
    private static partial int Close( int descriptor );
}

file static class LocalNames
{
    internal const string Close = "close";

    internal const string Syscall = "syscall";
}
