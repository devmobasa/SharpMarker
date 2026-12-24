using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Replay;

/// <summary>
/// What a playback under way does with an input, in the router's first row: before the overlay counts it as a press or a held key, and
/// before the pointer's capture and the surfaces see it. While one plays one way, a held key's repeat is swallowed, so a held command does
/// not run, and a fresh key, a click or a wheel turn stops it and is taken by doing so; a replay takes the clicks and wheel turns away from
/// its bar and menus. It sits below the tour card, whose Shift+Escape stops a playback itself.
/// <para>
/// It stays on the stack, drawing nothing and taking no pointer or key in the router's walk, rather than coming and going with a playback:
/// pushing and removing it would count as stack changes, which end the repeats of a key held across a playback, and a page change's sweep of
/// the other surfaces, which leaves a playback to end at its next tick, would take it while the playback still runs.
/// </para>
/// </summary>
internal sealed class PlaybackGuardSurface( PlaybackController playback ) : ISurface
{
    public SurfaceId Id { get; } = new( SurfaceNames.PlaybackGuard );

    public SurfaceTraits Traits => SurfaceTraits.HitTransparent | SurfaceTraits.Permanent;

    /// <summary>Just below the tour card, whose Shift+Escape the router offers first.</summary>
    public int StackOrder => 25;

    public bool WantsKeys => false;

    public bool GuardsInput( InputEvent input ) =>
        playback.OneWay && (input is KeyEvent { Pressed: true, Repeat: true } || StopsPlayback( input )) || playback.GuardsReplayInput( input );

    public Outcome? Guard( InputEvent input )
    {
        if ( !GuardsInput( input ) )
        {
            return null;
        }

        // A held command must not run through ordinary dispatch while playback owns input; releases still update the held-key state.
        if ( playback.OneWay && input is KeyEvent { Pressed: true, Repeat: true } )
        {
            return Outcome.Consumed;
        }

        if ( playback.OneWay && StopsPlayback( input ) )
        {
            return playback.Stop( );
        }

        return playback.ReplayInput( input );
    }

    /// <summary>A fresh key, a click or a wheel turn stops a playback; the repeat of a key held since it started does not.</summary>
    private static bool StopsPlayback( InputEvent input ) => input is KeyEvent { Pressed: true, Repeat: false } or PointerButton { Pressed: true } or Scrolled;

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    public Outcome Handle( InputEvent input ) => Outcome.Ignored;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
    }

    public long? NextDeadline( long now ) => null;
}
