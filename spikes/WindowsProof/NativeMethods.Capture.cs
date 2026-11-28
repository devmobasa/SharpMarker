using System.Runtime.InteropServices;

namespace SharpMarker.WindowsProof;

internal static unsafe partial class NativeMethods
{
    [LibraryImport( "d3d11.dll" )]
    internal static partial int D3D11CreateDevice( nint adapter, uint driver, nint software, uint flags, nint featureLevels, uint levelCount,
        uint sdkVersion, out nint device, nint featureLevel, out nint context );

    [LibraryImport( "d3d11.dll" )]
    internal static partial int CreateDirect3D11DeviceFromDXGIDevice( nint dxgiDevice, out nint graphicsDevice );

    [LibraryImport( "dwmapi.dll" )]
    internal static partial int DwmFlush( );

    [LibraryImport( "combase.dll" )]
    internal static partial int RoInitialize( uint type );

    [LibraryImport( "combase.dll" )]
    internal static partial void RoUninitialize( );

    [LibraryImport( "user32.dll" )]
    internal static partial nint MonitorFromPoint( Point point, uint flags );

    [LibraryImport( "user32.dll" )]
    [return: MarshalAs( UnmanagedType.Bool )]
    internal static partial bool IsWindowVisible( nint window );

}
