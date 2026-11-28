using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace SharpMarker.WindowsProof;

/// <summary>The Win32 calls the proof makes, with the constants from the Windows SDK headers (winuser.h, wtsapi32.h).</summary>
[SupportedOSPlatform( "windows" )]
internal static unsafe partial class NativeMethods
{
    // Extended window styles (winuser.h).
    internal const long WsExTransparent = 0x00000020;

    internal const long WsExToolWindow = 0x00000080;

    internal const long WsExTopmost = 0x00000008;

    internal const long WsExLayered = 0x00080000;

    internal const long WsExNoRedirectionBitmap = 0x00200000;

    internal const long WsExNoActivate = 0x08000000;

    internal const uint WsPopup = 0x80000000;

    internal const int GwlExStyle = -20;

    internal const int GwlpUserData = -21;

    // SetWindowPos.
    internal const nint HwndTopmost = -1;

    internal const uint SwpNoSize = 0x0001;

    internal const uint SwpNoMove = 0x0002;

    internal const uint SwpNoZOrder = 0x0004;

    internal const uint SwpNoActivate = 0x0010;

    internal const uint SwpFrameChanged = 0x0020;

    internal const int ShowHide = 0;

    internal const int ShowNoActivate = 4;

    internal const int CurrentDisplaySettings = -1;

    internal const uint UpdateAlpha = 0x00000002;

    internal const byte SourceOver = 0;

    internal const byte SourceAlpha = 1;

    internal const byte OpaqueAlpha = 255;

    internal const uint RgbColors = 0;

    internal const int BitsPerPixel = 32;

    internal const int PowerBroadcastHandled = 1;

    /// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.</summary>
    internal const nint PerMonitorAwareV2 = -4;

    // Messages.
    internal const uint WmHotKey = 0x0312;

    internal const uint WmWtsSessionChange = 0x02B1;

    internal const uint WmPowerBroadcast = 0x0218;

    internal const int PbtPowerSettingChange = 0x8013;

    internal const short KeyDownBit = unchecked(( short ) 0x8000);

    internal const int NotifyForThisSession = 0;

    internal const int DeviceNotifyWindowHandle = 0;

    /// <summary>GUID_SESSION_DISPLAY_STATUS: the interactive session's display turned off (0), on (1) or dimmed (2).</summary>
    internal static readonly Guid SessionDisplayStatus = new( "2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5" );

    [StructLayout( LayoutKind.Sequential )]
    internal struct WindowClass
    {
        internal uint Size;

        internal uint Style;

        internal delegate* unmanaged< nint, uint, nint, nint, nint > Procedure;

        internal int ClassExtra;

        internal int WindowExtra;

        internal nint Instance;

        internal nint Icon;

        internal nint Cursor;

        internal nint Background;

        internal char* MenuName;

        internal char* ClassName;

        internal nint SmallIcon;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct Rect
    {
        internal int Left;

        internal int Top;

        internal int Right;

        internal int Bottom;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct MonitorInfoEx
    {
        internal uint Size;

        internal Rect Monitor;

        internal Rect WorkArea;

        internal uint Flags;

        internal fixed char Device[32];
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct Point
    {
        internal int X;

        internal int Y;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct Size
    {
        internal int Width;

        internal int Height;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct BlendFunction
    {
        internal byte Operation;

        internal byte Flags;

        internal byte ConstantAlpha;

        internal byte AlphaFormat;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct BitmapHeader
    {
        internal uint Size;

        internal int Width;

        internal int Height;

        internal ushort Planes;

        internal ushort BitCount;

        internal uint Compression;

        internal uint ImageSize;

        internal int HorizontalResolution;

        internal int VerticalResolution;

        internal uint ColorsUsed;

        internal uint ColorsImportant;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct PowerSetting
    {
        internal Guid Setting;

        internal uint DataLength;

        internal int Data;
    }

    [LibraryImport( "kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16 )]
    internal static partial nint GetModuleHandle( string? name );

    [LibraryImport( "user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true )]
    internal static partial ushort RegisterClass( WindowClass* windowClass );

    [LibraryImport( "user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16 )]
    internal static partial nint CreateWindow( uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter );

    [LibraryImport( "user32.dll", EntryPoint = "DestroyWindow" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool DestroyWindow( nint window );

    [LibraryImport( "user32.dll", EntryPoint = "DefWindowProcW" )]
    internal static partial nint DefaultWindowProcedure( nint window, uint message, nint wParam, nint lParam );

    [LibraryImport( "user32.dll", EntryPoint = "GetWindowLongPtrW" )]
    internal static partial nint GetWindowLong( nint window, int index );

    [LibraryImport( "user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true )]
    internal static partial nint SetWindowLong( nint window, int index, nint value );

    [LibraryImport( "user32.dll", EntryPoint = "SetWindowPos", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool SetWindowPosition( nint window, nint insertAfter, int x, int y, int width, int height, uint flags );

    // DEVMODEW (wingdi.h). The operating system fills the complete record. Only dmSize and dmDisplayFrequency are used here.
    [StructLayout( LayoutKind.Explicit, Size = 220 )]
    internal struct DisplayMode
    {
        [FieldOffset( 68 )]
        internal ushort Size;

        [FieldOffset( 184 )]
        internal int Frequency;
    }

    [LibraryImport( "user32.dll", EntryPoint = "EnumDisplaySettingsW", StringMarshalling = StringMarshalling.Utf16 )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool EnumDisplaySettings( string outputName, int mode, DisplayMode* settings );

    [LibraryImport( "user32.dll", EntryPoint = "GetMonitorInfoW" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GetMonitorInfo( nint monitor, MonitorInfoEx* info );

    [LibraryImport( "user32.dll", EntryPoint = "GetWindowRect" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GetWindowRectangle( nint window, out Rect rectangle );

    [LibraryImport( "user32.dll", EntryPoint = "GetForegroundWindow" )]
    internal static partial nint GetForegroundWindow( );

    [LibraryImport( "user32.dll", EntryPoint = "RegisterHotKey", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool RegisterHotKey( nint window, int id, uint modifiers, uint key );

    [LibraryImport( "user32.dll", EntryPoint = "UnregisterHotKey", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool UnregisterHotKey( nint window, int id );

    [LibraryImport( "user32.dll", EntryPoint = "GetAsyncKeyState" )]
    internal static partial short GetAsyncKeyState( int key );

    [LibraryImport( "user32.dll", EntryPoint = "GetClientRect" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool GetClientRectangle( nint window, out Rect rectangle );

    [LibraryImport( "user32.dll", EntryPoint = "ClientToScreen" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool ClientToScreen( nint window, ref Point point );

    [LibraryImport( "user32.dll", EntryPoint = "SetForegroundWindow" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool SetForegroundWindow( nint window );

    [LibraryImport( "user32.dll", EntryPoint = "ShowWindow" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool ShowWindow( nint window, int command );

    [LibraryImport( "user32.dll", EntryPoint = "SetWindowRgn", SetLastError = true )]
    internal static partial int SetWindowRegion( nint window, nint region, [MarshalAs( UnmanagedType.Bool )] bool redraw );

    [LibraryImport( "gdi32.dll", EntryPoint = "CreateRectRgn" )]
    internal static partial nint CreateRectangleRegion( int left, int top, int right, int bottom );

    [LibraryImport( "user32.dll", EntryPoint = "GetDC" )]
    internal static partial nint GetDeviceContext( nint window );

    [LibraryImport( "user32.dll", EntryPoint = "ReleaseDC" )]
    internal static partial int ReleaseDeviceContext( nint window, nint context );

    [LibraryImport( "gdi32.dll", EntryPoint = "CreateCompatibleDC" )]
    internal static partial nint CreateCompatibleContext( nint context );

    [LibraryImport( "gdi32.dll", EntryPoint = "DeleteDC" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool DeleteContext( nint context );

    [LibraryImport( "gdi32.dll", EntryPoint = "CreateDIBSection", SetLastError = true )]
    internal static partial nint CreateDibSection( nint context, BitmapHeader* header, uint usage, out nint bits, nint section, uint offset );

    [LibraryImport( "gdi32.dll", EntryPoint = "SelectObject" )]
    internal static partial nint SelectObject( nint context, nint graphicsObject );

    [LibraryImport( "gdi32.dll", EntryPoint = "DeleteObject" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool DeleteObject( nint graphicsObject );

    [LibraryImport( "user32.dll", EntryPoint = "UpdateLayeredWindow", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool UpdateLayeredWindow( nint window, nint screen, Point* position, Size* size, nint source, Point* origin, uint key,
        BlendFunction* blend, uint flags );

    [LibraryImport( "user32.dll", EntryPoint = "GetThreadDpiAwarenessContext" )]
    internal static partial nint GetThreadDpiAwarenessContext( );

    [LibraryImport( "user32.dll", EntryPoint = "AreDpiAwarenessContextsEqual" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool AreDpiAwarenessContextsEqual( nint first, nint second );

    [LibraryImport( "wtsapi32.dll", EntryPoint = "WTSRegisterSessionNotification", SetLastError = true )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool RegisterSessionNotification( nint window, int flags );

    [LibraryImport( "wtsapi32.dll", EntryPoint = "WTSUnRegisterSessionNotification" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool UnregisterSessionNotification( nint window );

    [LibraryImport( "user32.dll", EntryPoint = "RegisterPowerSettingNotification", SetLastError = true )]
    internal static partial nint RegisterPowerSettingNotification( nint recipient, Guid* setting, int flags );

    [LibraryImport( "user32.dll", EntryPoint = "UnregisterPowerSettingNotification" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool UnregisterPowerSettingNotification( nint handle );
}
