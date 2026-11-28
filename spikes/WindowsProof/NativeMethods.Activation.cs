using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.WindowsProof;

internal static unsafe partial class NativeMethods
{
    [LibraryImport( "kernel32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GetNamedPipeClientSessionId( SafePipeHandle pipe, out uint clientSessionId );

    [LibraryImport( "kernel32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GetNamedPipeServerSessionId( SafePipeHandle pipe, out uint serverSessionId );
}
