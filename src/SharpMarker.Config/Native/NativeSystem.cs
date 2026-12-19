using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.Config.Native;

/// <summary>Snapshot of glibc's <c>struct mallinfo2</c> returned by <see cref="NativeSystem.ReadGlibcAllocatorInfo"/>.</summary>
[StructLayout( LayoutKind.Sequential )]
public readonly record struct GlibcAllocatorInfo( ulong Arena, ulong Ordblks, ulong Smblks, ulong Hblks, ulong Hblkhd, ulong Usmblks,
    ulong Fsmblks, ulong Uordblks, ulong Fordblks, ulong Keepcost );

/// <summary>Process, pipe and C-library calls shared by higher layers so those assemblies stay free of native imports and unsafe blocks.</summary>
public static partial class NativeSystem
{
    private const short PollIn = 0x1;

    private const short PollHangUp = 0x10;

    /// <summary>
    /// glibc's shared-object name. Other C libraries do not provide it, so the call fails to bind
    /// there and is skipped. It is resolved at the first call, also in Native AOT builds.
    /// </summary>
    private const string GlibcLibrary = "libc.so.6";

    private const string MalloptEntryPoint = "mallopt";

    private const string Mallinfo2EntryPoint = "mallinfo2";

    private const string MallocTrimEntryPoint = "malloc_trim";

    private const string UnsetenvEntryPoint = "unsetenv";

    /// <summary>The calling process's effective POSIX user id.</summary>
    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Geteuid )]
    public static partial uint EffectiveUserId( );

    /// <summary>Removes <paramref name="name"/> from the native POSIX environment block.</summary>
    [LibraryImport( NativeNames.Libc, EntryPoint = UnsetenvEntryPoint, StringMarshalling = StringMarshalling.Utf8 )]
    public static partial int UnsetEnvironmentVariable( string name );

    /// <summary>Applies a glibc <c>mallopt(parameter, value)</c> setting; returns 1 on success and 0 on error.</summary>
    [LibraryImport( GlibcLibrary, EntryPoint = MalloptEntryPoint )]
    public static partial int SetGlibcMallocOption( int parameter, int value );

    /// <summary>Reads glibc's current heap statistics via <c>mallinfo2()</c>.</summary>
    [LibraryImport( GlibcLibrary, EntryPoint = Mallinfo2EntryPoint )]
    public static partial GlibcAllocatorInfo ReadGlibcAllocatorInfo( );

    /// <summary>Releases free memory at the top of glibc's heap via <c>malloc_trim(padding)</c>.</summary>
    [LibraryImport( GlibcLibrary, EntryPoint = MallocTrimEntryPoint )]
    public static partial int TrimGlibcMalloc( nuint padding );

    /// <summary>Whether no writer remains open on <paramref name="pipe"/>.</summary>
    public static bool IsPipeHungUp( SafePipeHandle pipe )
    {
        ArgumentNullException.ThrowIfNull( pipe );

        var probe = new PollDescriptor { Descriptor = ( int ) pipe.DangerousGetHandle( ), Events = PollIn };

        return Poll( ref probe, 1, 0 ) == 1 && (probe.Returned & PollHangUp) != 0;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct PollDescriptor
    {
        public int Descriptor;

        public short Events;

        public short Returned;
    }

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Poll, SetLastError = true )]
    private static partial int Poll( ref PollDescriptor descriptors, nuint count, int timeout );
}
