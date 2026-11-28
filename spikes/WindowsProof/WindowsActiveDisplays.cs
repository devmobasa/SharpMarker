using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;

namespace SharpMarker.WindowsProof;

/// <summary>Reads active source-to-target paths without changing display or window state.</summary>
[SupportedOSPlatform( "windows" )]
internal static unsafe partial class WindowsActiveDisplays
{
    internal static IReadOnlyList<WindowsDisplayPath> Read( )
    {
        for ( var attempt = 0; attempt < MaximumAttempts; attempt++ )
        {
            if ( GetDisplayConfigBufferSizes( ActivePaths, out var pathCount, out var modeCount ) != 0 ||
                 pathCount == 0 || modeCount == 0 || pathCount > MaximumEntries || modeCount > MaximumEntries )
            {
                break;
            }

            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];
            var status = ReadPaths( paths, modes, ref pathCount, ref modeCount );
            if ( status == InsufficientBuffer )
            {
                continue;
            }

            return status == 0 ? Describe( paths.AsSpan( 0, ( int ) pathCount ), modes.AsSpan( 0, ( int ) modeCount ) ) : [];
        }

        return [];
    }

    private static int ReadPaths( PathInfo[] paths, ModeInfo[] modes, ref uint pathCount, ref uint modeCount )
    {
        fixed ( PathInfo* pathBuffer = paths )
        {
            fixed ( ModeInfo* modeBuffer = modes )
            {
                return QueryDisplayConfig( ActivePaths, ref pathCount, pathBuffer, ref modeCount, modeBuffer, null );
            }
        }
    }

    private static WindowsDisplayPath[] Describe( ReadOnlySpan<PathInfo> paths, ReadOnlySpan<ModeInfo> modes )
    {
        var result = new WindowsDisplayPath[paths.Length];
        for ( var index = 0; index < paths.Length; index++ )
        {
            ref readonly var path = ref paths[index];
            var alias = SourceName( path.Source );
            var (device, name) = TargetName( path.Target );
            var (modeIndex, cloneGroup) = SourceModeSlots( path.Flags, path.Source.ModeIndex );
            var bounds = SourceBounds( path.Source, modes, modeIndex );
            result[index] = new( alias, bounds, device, name, cloneGroup );
        }

        return result;
    }

    /// <summary>
    /// Decodes the union in DISPLAYCONFIG_PATH_SOURCE_INFO. A path with DISPLAYCONFIG_PATH_SUPPORT_VIRTUAL_MODE holds cloneGroupId in the
    /// low 16 bits and sourceModeInfoIdx in the high 16 bits, each 0xFFFF when it has none; any other path holds a whole modeInfoIdx.
    /// Windows uses cloneGroupId only when the source mode index is not specified, so a path with a source mode belongs to no group.
    /// </summary>
    internal static (uint ModeIndex, ushort? CloneGroup) SourceModeSlots( uint pathFlags, uint modeInfo )
    {
        if ( (pathFlags & SupportsVirtualMode) == 0 )
        {
            return (modeInfo, null);
        }

        var sourceMode = modeInfo >> 16;
        var cloneGroup = ( ushort ) (modeInfo & ushort.MaxValue);

        return (sourceMode, sourceMode == NoSourceMode && cloneGroup != NoCloneGroup ? cloneGroup : null);
    }

    private static PixelRect? SourceBounds( PathSource source, ReadOnlySpan<ModeInfo> modes, uint index )
    {
        if ( index >= modes.Length )
        {
            return null;
        }

        ref readonly var mode = ref modes[( int ) index];
        var pixel = mode.Source;
        if ( mode.Type != SourceModeType || mode.Id != source.Id || !mode.Adapter.Equals( source.Adapter ) ||
             pixel.Width is 0 or > int.MaxValue || pixel.Height is 0 or > int.MaxValue )
        {
            return null;
        }

        return new( pixel.X, pixel.Y, ( int ) pixel.Width, ( int ) pixel.Height );
    }

    private static string? SourceName( PathSource source )
    {
        var name = new SourceDeviceName { Header = new( GetSourceName, sizeof( SourceDeviceName ), source.Adapter, source.Id ) };

        return DisplayConfigGetDeviceInfo( &name.Header ) == 0 ? ReadString( name.Name, SourceNameLength ) : null;
    }

    private static (string? Device, string? Name) TargetName( PathTarget target )
    {
        if ( target.Available == 0 )
        {
            return (null, null);
        }

        var name = new TargetDeviceName { Header = new( GetTargetName, sizeof( TargetDeviceName ), target.Adapter, target.Id ) };

        return DisplayConfigGetDeviceInfo( &name.Header ) == 0
            ? (ReadString( name.Path, TargetPathLength ), ReadString( name.Name, TargetNameLength ))
            : (null, null);
    }

    private static string? ReadString( char* text, int capacity )
    {
        var chars = new ReadOnlySpan<char>( text, capacity );
        var end = chars.IndexOf( '\0' );

        // Only use complete strings as identity hints.
        return end > 0 ? new string( chars[..end] ) : null;
    }

    private const uint ActivePaths = 0x00000002 | 0x00000010; // QDC_ONLY_ACTIVE_PATHS | QDC_VIRTUAL_MODE_AWARE

    private const uint SupportsVirtualMode = 0x00000008; // DISPLAYCONFIG_PATH_SUPPORT_VIRTUAL_MODE

    private const ushort NoCloneGroup = 0xffff; // DISPLAYCONFIG_PATH_CLONE_GROUP_INVALID

    private const uint NoSourceMode = 0xffff; // DISPLAYCONFIG_PATH_SOURCE_MODE_IDX_INVALID

    private const int InsufficientBuffer = 122;

    private const int MaximumAttempts = 4;

    private const int MaximumEntries = 65536;

    private const uint SourceModeType = 1;

    private const uint GetSourceName = 1;

    private const uint GetTargetName = 2;

    private const int SourceNameLength = 32;

    private const int TargetNameLength = 64;

    private const int TargetPathLength = 128;

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct AdapterId( uint Low, int High );

    [StructLayout( LayoutKind.Sequential )]
    private struct PathInfo
    {
        internal PathSource Source;

        internal PathTarget Target;

        internal uint Flags;
    }

    [StructLayout( LayoutKind.Explicit, Size = 20 )]
    private struct PathSource
    {
        [FieldOffset( 0 )]
        internal AdapterId Adapter;

        [FieldOffset( 8 )]
        internal uint Id;

        [FieldOffset( 12 )]
        internal uint ModeIndex;
    }

    [StructLayout( LayoutKind.Explicit, Size = 48 )]
    private struct PathTarget
    {
        [FieldOffset( 0 )]
        internal AdapterId Adapter;

        [FieldOffset( 8 )]
        internal uint Id;

        [FieldOffset( 40 )]
        internal int Available;
    }

    // DISPLAYCONFIG_MODE_INFO includes a union whose largest member is the 48-byte target signal description.
    [StructLayout( LayoutKind.Explicit, Size = 64 )]
    private struct ModeInfo
    {
        [FieldOffset( 0 )]
        internal uint Type;

        [FieldOffset( 4 )]
        internal uint Id;

        [FieldOffset( 8 )]
        internal AdapterId Adapter;

        [FieldOffset( 16 )]
        internal SourceMode Source;
    }

    [StructLayout( LayoutKind.Explicit, Size = 20 )]
    private struct SourceMode
    {
        [FieldOffset( 0 )]
        internal uint Width;

        [FieldOffset( 4 )]
        internal uint Height;

        [FieldOffset( 12 )]
        internal int X;

        [FieldOffset( 16 )]
        internal int Y;
    }

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct DeviceInfoHeader( uint Type, int Size, AdapterId Adapter, uint Id );

    [StructLayout( LayoutKind.Sequential )]
    private struct SourceDeviceName
    {
        internal DeviceInfoHeader Header;

        internal fixed char Name[SourceNameLength];
    }

    [StructLayout( LayoutKind.Explicit, Size = 420 )]
    private struct TargetDeviceName
    {
        [FieldOffset( 0 )]
        internal DeviceInfoHeader Header;

        [FieldOffset( 36 )]
        internal fixed char Name[TargetNameLength];

        [FieldOffset( 164 )]
        internal fixed char Path[TargetPathLength];
    }

    [LibraryImport( "user32.dll" )]
    private static partial int GetDisplayConfigBufferSizes( uint flags, out uint paths, out uint modes );

    [LibraryImport( "user32.dll" )]
    private static partial int QueryDisplayConfig( uint flags, ref uint paths, PathInfo* pathBuffer, ref uint modes, ModeInfo* modeBuffer, uint* topology );

    [LibraryImport( "user32.dll" )]
    private static partial int DisplayConfigGetDeviceInfo( DeviceInfoHeader* request );
}
