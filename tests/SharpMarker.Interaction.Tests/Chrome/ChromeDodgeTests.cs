using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Controls that dodge: while a stroke or another contact under way on the canvas comes near floating chrome, the chrome slides aside, the
/// shortest way clear, and back once the contact has gone; a pointer merely hovering moves nothing, and the chrome is hit where it shows.
/// </summary>
public sealed partial class ChromeDodgeTests
{
    private static readonly Size2 Output = new( 1280, 800 );

    /// <summary>A chip drawn shifted, which notes where a press reached it in its own coordinates.</summary>
    private sealed class ShiftedChip( Rect2 bounds ) : ISurface
    {
        public SurfaceId Id { get; } = new( "chip" );

        public SurfaceTraits Traits => SurfaceTraits.None;

        public bool WantsKeys => false;

        public Vector2 Shift { get; init; }

        public Point2? Pressed { get; private set; }

        public bool Contains( Point2 point ) => bounds.Contains( point );

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

        public Outcome Handle( InputEvent input )
        {
            if ( input is PointerButton { Pressed: true } button )
            {
                Pressed = button.Position;
            }

            return Outcome.Consumed;
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }
}
