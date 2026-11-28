using FractionalScale;

namespace SharpMarker.Platform.Wayland;

/// <summary>A host's preferred fractional scale: the host paints again at the new scale with every monitor's next turn.</summary>
internal sealed class FractionalScaleEvents( OverlayHost host, Action requestFrame ) : WpFractionalScaleV1.IEvents
{
    public void OnPreferredScale( uint scale )
    {
        if ( scale == 0 )
        {
            throw new InvalidDataException( "A fractional scale must be positive." );
        }

        host.FractionalUnits = scale;
        requestFrame( );
    }
}
