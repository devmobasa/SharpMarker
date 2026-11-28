using global::Wayland;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Combines one pointer frame's wheel events, keeping only the highest precision reported for each axis.</summary>
internal sealed class SeatScroll( Action<ScrollAxis, float, ScrollSource> dispatch )
{
    internal const int ContinuousPrecision = 0;

    internal const int DiscretePrecision = 1;

    internal const int Value120Precision = 2;

    private const int AxisCount = 2;

    private const int NoPrecision = -1;

    private readonly float[] _steps = new float[AxisCount];

    private readonly int[] _precision = [NoPrecision, NoPrecision];

    internal ScrollSource Source { get; set; }

    internal void Clear( )
    {
        Array.Clear( _steps );
        Array.Fill( _precision, NoPrecision );
        Source = ScrollSource.Unknown;
    }

    internal void Add( WlPointer.AxisEnum axis, float steps, int precision )
    {
        var index = ( int ) axis;
        if ( index is < 0 or >= AxisCount )
        {
            return;
        }

        if ( precision > _precision[index] )
        {
            _steps[index] = steps;
            _precision[index] = precision;
        }
        else if ( precision == _precision[index] )
        {
            _steps[index] += steps;
        }
    }

    internal void Flush( )
    {
        for ( var index = 0; index < _precision.Length; index++ )
        {
            if ( _precision[index] >= 0 )
            {
                if ( _steps[index] != 0 )
                {
                    // Wayland measures vertical scroll downward; input steps count upward, so a notch up reads as +1.
                    var steps = ( ScrollAxis ) index == ScrollAxis.Vertical ? -_steps[index] : _steps[index];
                    dispatch( ( ScrollAxis ) index, steps, Source );
                }

                _steps[index] = 0;
                _precision[index] = NoPrecision;
            }
        }

        Source = ScrollSource.Unknown;
    }
}
