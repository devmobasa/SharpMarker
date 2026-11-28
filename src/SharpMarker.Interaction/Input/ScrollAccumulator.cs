namespace SharpMarker.Interaction.Input;

/// <summary>Each list owns its fractional remainder; horizontal gestures never become vertical navigation.</summary>
internal sealed class ScrollAccumulator
{
    private float _pending;

    internal int Take( Scrolled input )
    {
        if ( input.Axis != ScrollAxis.Vertical )
        {
            return 0;
        }

        _pending += input.Steps;
        var whole = ( int ) _pending;
        _pending -= whole;

        return whole;
    }
}
