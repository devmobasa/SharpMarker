using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.WindowsProof;

[SupportedOSPlatform( "windows" )]
internal sealed unsafe class NativeWindowsClipboard : IWindowsClipboard
{
    // A message-only window supplies ownership to EmptyClipboard without a visible or activatable window.
    private readonly nint _owner = CreateOwner( );

    private uint _shapesFormat;

    private uint _pngFormat;

    public void WaitForWork( AutoResetEvent ready )
    {
        var handle = ready.SafeWaitHandle.DangerousGetHandle( );
        while ( true )
        {
            var result = NativeMethods.WaitForClipboardWork( 1, &handle, uint.MaxValue, QueueAllInput, InputAvailable );
            if ( result == WorkSignaled )
            {
                return;
            }

            if ( result != MessagesReady )
            {
                throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
            }

            while ( NativeMethods.PeekMessage( out var message, 0, 0, 0, RemoveMessage ) )
            {
                NativeMethods.DispatchMessage( in message );
            }
        }
    }

    public string? ReadText( ClipboardTransfer transfer ) => Read( UnicodeText, transfer, WindowsClipboardText.Decode );

    public void WriteText( string text, ClipboardTransfer transfer )
    {
        var prepared = WindowsClipboardText.Prepare( text );
        var size = (prepared.Length + 1) * sizeof( char );
        Publish( UnicodeText, size, transfer, buffer => prepared.AsSpan( ).CopyTo( MemoryMarshal.Cast<byte, char>( buffer ) ) );
    }

    public byte[]? ReadShapes( ClipboardTransfer transfer ) => Read( Format( ref _shapesFormat, ShapeClipboardCodec.Mime ), transfer,
        WindowsClipboardShapes.Decode );

    public byte[]? ReadPng( ClipboardTransfer transfer ) => Read( Format( ref _pngFormat, PngFormatName ), transfer, WindowsClipboardPng.Decode );

    public void WriteShapes( byte[] bytes, ClipboardTransfer transfer )
    {
        var size = WindowsClipboardShapes.SizeFor( bytes.Length );
        Publish( Format( ref _shapesFormat, ShapeClipboardCodec.Mime ), size, transfer, buffer => WindowsClipboardShapes.Pack( bytes, buffer ) );
    }

    private static uint Format( ref uint format, string name )
    {
        if ( format == 0 )
        {
            format = NativeMethods.RegisterClipboardFormat( name );
            if ( format == 0 )
            {
                throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
            }
        }

        return format;
    }

    private T? Read<T>( uint format, ClipboardTransfer transfer, Func<nuint, nint, T> decode ) where T : class
    {
        Open( );
        try
        {
            if ( !NativeMethods.IsClipboardFormatAvailable( format ) )
            {
                return null;
            }

            transfer.Check( );
            var memory = NativeMethods.GetClipboardData( format );
            transfer.Check( );
            if ( memory == 0 )
            {
                throw new PreviewClipboardException( WorkerNoticeId.ClipboardReadFailed );
            }

            var size = NativeMethods.GlobalSize( memory );
            var address = NativeMethods.GlobalLock( memory );
            if ( address == 0 )
            {
                throw new PreviewClipboardException( WorkerNoticeId.ClipboardReadFailed );
            }

            try
            {
                return decode( size, address );
            }
            finally
            {
                NativeMethods.GlobalUnlock( memory );
            }
        }
        finally
        {
            NativeMethods.CloseClipboard( );
        }
    }

    private void Publish( uint format, int size, ClipboardTransfer transfer, Action<Span<byte>> fill )
    {
        var memory = NativeMethods.GlobalAlloc( MoveableZeroedMemory, ( nuint ) size );
        if ( memory == 0 )
        {
            throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
        }

        try
        {
            var address = NativeMethods.GlobalLock( memory );
            if ( address == 0 )
            {
                throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
            }

            try
            {
                fill( new Span<byte>( ( void* ) address, size ) );
            }
            finally
            {
                NativeMethods.GlobalUnlock( memory );
            }

            transfer.Check( );
            Open( );
            try
            {
                transfer.BeginPublication( );
                if ( !NativeMethods.EmptyClipboard( ) || NativeMethods.SetClipboardData( format, memory ) == 0 )
                {
                    throw new PreviewClipboardException( WorkerNoticeId.ClipboardCopyFailed );
                }

                // A nonzero HGLOBAL transfers ownership immediately and remains available after this process exits.
                memory = 0;
            }
            finally
            {
                NativeMethods.CloseClipboard( );
            }
        }
        finally
        {
            if ( memory != 0 )
            {
                NativeMethods.GlobalFree( memory );
            }
        }
    }

    private void Open( )
    {
        if ( !NativeMethods.OpenClipboard( _owner ) )
        {
            throw new PreviewClipboardException( WorkerNoticeId.SystemClipboardBusy );
        }
    }

    public void Dispose( ) => NativeMethods.DestroyWindow( _owner );

    private static nint CreateOwner( )
    {
        var owner = NativeMethods.CreateWindow( 0, "STATIC", "", 0, 0, 0, 0, 0, MessageOnly, 0, 0, 0 );
        if ( owner == 0 )
        {
            throw new Win32Exception( Marshal.GetLastPInvokeError( ) );
        }

        return owner;
    }

    private const nint MessageOnly = -3;

    private const uint UnicodeText = 13;

    private const string PngFormatName = "PNG";

    private const uint MoveableZeroedMemory = 0x0042;

    private const uint WorkSignaled = 0;

    private const uint MessagesReady = 1;

    private const uint QueueAllInput = 0x04FF;

    private const uint InputAvailable = 0x0004;

    private const uint RemoveMessage = 0x0001;
}

internal static unsafe class WindowsClipboardText
{
    internal const int MaximumBytes = 64 * 1024;

    internal static string Prepare( string text )
    {
        CheckSize( ( ulong ) text.Length );
        if ( text.Contains( '\0' ) )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ClipboardCopyFailed );
        }

        var windowsText = text.Replace( "\r\n", "\n", StringComparison.Ordinal )
            .Replace( '\r', '\n' )
            .Replace( "\n", "\r\n", StringComparison.Ordinal );
        CheckSize( ( ulong ) windowsText.Length );

        return windowsText;
    }

    internal static string Decode( nuint size, nint address )
    {
        if ( size > MaximumBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ClipboardTextTooLarge );
        }

        var text = new ReadOnlySpan<char>( ( void* ) address, ( int ) size / sizeof( char ) );
        var end = text.IndexOf( '\0' );
        if ( end < 0 )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ClipboardReadFailed );
        }

        return new string( text[..end] );
    }

    private static void CheckSize( ulong characters )
    {
        if ( characters >= MaximumBytes / sizeof( char ) )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ClipboardTextTooLarge );
        }
    }
}
