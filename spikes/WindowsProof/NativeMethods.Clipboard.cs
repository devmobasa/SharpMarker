using System.Runtime.InteropServices;

namespace SharpMarker.WindowsProof;

internal static unsafe partial class NativeMethods
{
    // Clipboard ownership, global memory and the dedicated STA's message pump (winuser.h, winbase.h).
    [LibraryImport( "user32.dll", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool OpenClipboard( nint owner );

    [LibraryImport( "user32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool CloseClipboard( );

    [LibraryImport( "user32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool EmptyClipboard( );

    [LibraryImport( "user32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool IsClipboardFormatAvailable( uint format );

    [LibraryImport( "user32.dll", EntryPoint = "RegisterClipboardFormatW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16 )]
    internal static partial uint RegisterClipboardFormat( string format );

    [LibraryImport( "user32.dll" )]
    internal static partial nint GetClipboardData( uint format );

    [LibraryImport( "user32.dll" )]
    internal static partial nint SetClipboardData( uint format, nint memory );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    internal static partial nint GlobalAlloc( uint flags, nuint size );

    [LibraryImport( "kernel32.dll", SetLastError = true )]
    internal static partial nint GlobalLock( nint memory );

    [LibraryImport( "kernel32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GlobalUnlock( nint memory );

    [LibraryImport( "kernel32.dll" )]
    internal static partial nuint GlobalSize( nint memory );

    [LibraryImport( "kernel32.dll" )]
    internal static partial nint GlobalFree( nint memory );

    [LibraryImport( "user32.dll", EntryPoint = "MsgWaitForMultipleObjectsEx", SetLastError = true )]
    internal static partial uint WaitForClipboardWork( uint count, nint* handles, uint milliseconds, uint mask, uint flags );

    [LibraryImport( "user32.dll", EntryPoint = "PeekMessageW" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool PeekMessage( out Message message, nint window, uint first, uint last, uint flags );

    [LibraryImport( "user32.dll", EntryPoint = "DispatchMessageW" )]
    internal static partial nint DispatchMessage( in Message message );

    [StructLayout( LayoutKind.Sequential )]
    internal struct Message
    {
        internal nint Window;

        internal uint Id;

        internal nint WParam;

        internal nint LParam;

        internal uint Time;

        internal int X;

        internal int Y;

        internal uint Private;
    }
}
