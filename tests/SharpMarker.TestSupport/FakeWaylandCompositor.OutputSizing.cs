using System.Buffers.Binary;

namespace SharpMarker.TestSupport;

internal sealed partial class FakeWaylandCompositor
{
    private const int ScaleUnitsPerInteger = 120;

    private readonly Dictionary<uint, FakeOutput> _roleOutputs = [];

    internal bool SurfaceSizeFromOutput { get; init; }

    private (int Width, int Height) ConfigureSize( uint surface ) => SurfaceSizeFromOutput && _roleOutputs.TryGetValue( surface, out var output )
        ? (output.LogicalWidth, output.LogicalHeight)
        : SurfaceSize;

    private bool HandleScalingRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "wp_fractional_scale_manager_v1/1":
                var fractional = Create( args, "wp_fractional_scale_v1" );
                var surface = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                var units = FractionalUnits( surface );
                Send( fractional, 0, U32( ( uint ) units ) );
                Record( "fractional scale " + units );

                return true;
            case "wp_viewporter/1":
                Create( args, "wp_viewport" );

                return true;
            case "wp_viewport/1":
                return true;
            case "wp_viewport/2":
                Record( $"viewport {BinaryPrimitives.ReadInt32LittleEndian( args )},{BinaryPrimitives.ReadInt32LittleEndian( args[4..] )}" );

                return true;
            case "wp_fractional_scale_v1/0" or "wp_viewport/0":
                Destroy( sender );

                return true;
            default:
                return false;
        }
    }

    private int FractionalUnits( uint surface )
    {
        if ( _roleOutputs.TryGetValue( surface, out var output ) )
        {
            return output.ModeWidth * ScaleUnitsPerInteger / output.LogicalWidth;
        }

        return ScaleUnitsPerInteger;
    }
}
