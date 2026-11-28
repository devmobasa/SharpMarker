using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Domain;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace SharpMarker.WindowsProof;

/// <summary>D3D11 resource ownership for one capture on a worker thread.</summary>
[SupportedOSPlatform( "windows10.0.19041" )]
internal sealed unsafe class WindowsCaptureDevice : IDisposable
{
    private readonly ComReference _device;

    private readonly ComReference _context;

    private ComReference? _staging;

    private (int Width, int Height) _stagingSize;

    internal WindowsCaptureDevice( )
    {
        var status = NativeMethods.D3D11CreateDevice( 0, HardwareDriver, 0, BgraSupport, 0, 0, SdkVersion,
            out var device, 0, out var context );
        _device = new( device );
        _context = new( context );
        try
        {
            Marshal.ThrowExceptionForHR( status );
            using var dxgi = _device.Query( DxgiDevice );
            Marshal.ThrowExceptionForHR( NativeMethods.CreateDirect3D11DeviceFromDXGIDevice( dxgi.Handle, out var inspectable ) );
            using var owned = new ComReference( inspectable );
            Projected = MarshalInterface<IDirect3DDevice>.FromAbi( inspectable );
        }
        catch
        {
            _context.Dispose( );
            _device.Dispose( );

            throw;
        }
    }

    internal IDirect3DDevice Projected { get; }

    internal RasterPixels? Read( IDirect3DSurface surface, int width, int height, CancellationToken stop )
    {
        using var surfaceReference = MarshalInterface<IDirect3DSurface>.CreateMarshaler( surface );
        using var access = ComReference.Query( surfaceReference.ThisPtr, DxgiInterfaceAccess );
        var iid = Texture2D;
        var getTexture = ( delegate* unmanaged[Stdcall]< nint, Guid*, nint*, int > ) Slot( access.Handle, GetDxgiInterface );
        nint texture;
        Marshal.ThrowExceptionForHR( getTexture( access.Handle, &iid, &texture ) );
        using var source = new ComReference( texture );

        TextureDescription description;
        var getDescription = ( delegate* unmanaged[Stdcall]< nint, TextureDescription*, void > ) Slot( texture, GetTextureDescription );
        getDescription( texture, &description );
        if ( description.Format != Bgra8 || description.SampleCount != 1 ||
             !WindowsCapturePixels.ValidContent( width, height, description.Width, description.Height ) )
        {
            return null;
        }

        var destination = StagingTexture( width, height );

        stop.ThrowIfCancellationRequested( );
        var content = new TextureBox { Right = ( uint ) width, Bottom = ( uint ) height, Back = 1 };
        var copy = ( delegate* unmanaged[Stdcall]< nint, nint, uint, uint, uint, uint, nint, uint, TextureBox*, void > )
            Slot( _context.Handle, CopySubresourceRegion );
        copy( _context.Handle, destination, 0, 0, 0, 0, texture, 0, &content );
        var flush = ( delegate* unmanaged[Stdcall]< nint, void > ) Slot( _context.Handle, FlushContext );
        flush( _context.Handle );

        return ReadMapped( destination, width, height, stop );
    }

    internal nint StagingTexture( int width, int height )
    {
        if ( _staging is { } existing && _stagingSize == (width, height) )
        {
            return existing.Handle;
        }

        var staging = new TextureDescription
        {
            Width = ( uint ) width,
            Height = ( uint ) height,
            MipLevels = 1,
            ArraySize = 1,
            Format = Bgra8,
            SampleCount = 1,
            Usage = StagingUsage,
            CpuAccess = CpuRead
        };
        var create = ( delegate* unmanaged[Stdcall]< nint, TextureDescription*, nint, nint*, int > ) Slot( _device.Handle, CreateTexture2D );
        nint destination;
        Marshal.ThrowExceptionForHR( create( _device.Handle, &staging, 0, &destination ) );
        _staging?.Dispose( );
        _staging = new( destination );
        _stagingSize = (width, height);

        return destination;
    }

    private RasterPixels? ReadMapped( nint destination, int width, int height, CancellationToken stop )
    {
        var context = _context.Handle;
        var map = ( delegate* unmanaged[Stdcall]< nint, nint, uint, uint, uint, MappedTexture*, int > ) Slot( context, MapTexture );
        MappedTexture mapped;
        while ( true )
        {
            stop.ThrowIfCancellationRequested( );
            var status = map( context, destination, 0, MapRead, MapDoNotWait, &mapped );
            if ( status != StillDrawing )
            {
                Marshal.ThrowExceptionForHR( status );

                break;
            }

            stop.WaitHandle.WaitOne( 5 );
        }

        try
        {
            return WindowsCapturePixels.Copy( mapped.Data, mapped.RowPitch, width, height, stop );
        }
        finally
        {
            var unmap = ( delegate* unmanaged[Stdcall]< nint, nint, uint, void > ) Slot( context, UnmapTexture );
            unmap( context, destination, 0 );
        }
    }

    internal void CheckDevice( )
    {
        var removedReason = ( delegate* unmanaged[Stdcall]< nint, int > ) Slot( _device.Handle, GetDeviceRemovedReason );
        Marshal.ThrowExceptionForHR( removedReason( _device.Handle ) );
    }

    public void Dispose( )
    {
        try
        {
            Projected.Dispose( );
        }
        finally
        {
            _staging?.Dispose( );
            _context.Dispose( );
            _device.Dispose( );
        }
    }

    // Slots from d3d11.h and windows.graphics.directx.direct3d11.interop.h, including inherited IUnknown entries.
    internal static nint Slot( nint instance, int index ) => (*( nint** ) instance)[index];

    private static readonly Guid DxgiDevice = new( "54ec77fa-1377-44e6-8c32-88fd5f44c84c" );

    private static readonly Guid DxgiInterfaceAccess = new( "a9b3d012-3df2-4ee3-b8d1-8695f457d3c1" );

    private static readonly Guid Texture2D = new( "6f15aaf2-d208-4e89-9ab4-489535d34f9c" );

    private const uint HardwareDriver = 1;

    private const uint BgraSupport = 0x20;

    private const uint SdkVersion = 7;

    private const uint Bgra8 = 87;

    private const uint StagingUsage = 3;

    private const uint CpuRead = 0x20000;

    private const uint MapRead = 1;

    private const uint MapDoNotWait = 0x100000;

    private const int StillDrawing = unchecked(( int ) 0x887A000A);

    private const int GetDxgiInterface = 3;

    private const int CreateTexture2D = 5;

    private const int GetTextureDescription = 10;

    private const int MapTexture = 14;

    private const int UnmapTexture = 15;

    private const int GetDeviceRemovedReason = 39;

    private const int CopySubresourceRegion = 46;

    private const int FlushContext = 111;

    [StructLayout( LayoutKind.Sequential )]
    private struct TextureDescription
    {
        internal uint Width;

        internal uint Height;

        internal uint MipLevels;

        internal uint ArraySize;

        internal uint Format;

        internal uint SampleCount;

        internal uint SampleQuality;

        internal uint Usage;

        internal uint Bind;

        internal uint CpuAccess;

        internal uint Misc;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct TextureBox
    {
        internal uint Left;

        internal uint Top;

        internal uint Front;

        internal uint Right;

        internal uint Bottom;

        internal uint Back;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct MappedTexture
    {
        internal nint Data;

        internal uint RowPitch;

        internal uint DepthPitch;
    }
}

[SupportedOSPlatform( "windows" )]
internal sealed class ComReference( nint handle ) : IDisposable
{
    internal nint Handle { get; private set; } = handle;

    internal ComReference Query( Guid iid ) => Query( Handle, iid );

    internal static ComReference Query( nint instance, Guid iid )
    {
        Marshal.ThrowExceptionForHR( Marshal.QueryInterface( instance, in iid, out var result ) );

        return new( result );
    }

    public void Dispose( )
    {
        if ( Handle != 0 )
        {
            Marshal.Release( Handle );
            Handle = 0;
        }
    }
}
