using System.Diagnostics.CodeAnalysis;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>When the toolbar follows the pointer to another monitor: after a rest there, or at once after a click there.</summary>
public sealed partial class MonitorPolicy<THost>
{
    /// <summary>How long the pointer rests on another monitor before the toolbar and keyboard follow it.</summary>
    private static readonly TimeSpan FollowRest = TimeSpan.FromMilliseconds( 500 );

    /// <summary>The monitor the pointer moved to, and since when it has been there.</summary>
    private (THost Host, long Since)? _following;

    /// <summary>A press began on another monitor; the toolbar follows once it is released.</summary>
    private THost? _pressedOn;

    /// <summary>How many times the pointer had moved when Next or Previous monitor last moved the toolbar; it stays until the pointer moves.</summary>
    private long _motionsAtMove = -1;

    /// <summary>How long until the pointer has rested long enough on the monitor it moved to; null while it rests on none.</summary>
    public TimeSpan? FollowDelay => _following is { } following ? RestLeft( following.Since ) : null;

    /// <summary>
    /// Where the toolbar and keyboard follow the pointer on this turn, if anywhere: to a monitor it has rested on for <see cref="FollowRest"/>
    /// without a button held, or to the monitor a click was on once it is released, so the click lands where it was aimed. Nothing moves
    /// during a press, a text edit or while a menu or dialog is open, and a monitor chosen with Next or Previous monitor keeps them until the
    /// pointer moves. A monitor that keeps the toolbar keeps it instead.
    /// </summary>
    /// <param name="pointed">The monitor under the pointer, or null while the pointer is on none of them.</param>
    /// <param name="held">A mouse button is down.</param>
    /// <param name="motions">How many times the pointer has moved or arrived over the overlay.</param>
    /// <param name="pressed">The other monitor a press went nowhere on since the last turn, and whether it touched there.</param>
    public THost? Follow( THost? pointed, bool held, long motions, (THost Host, bool Touched)? pressed )
    {
        if ( PinnedHost is { } pinned )
        {
            return KeepPinnedToolbar( pinned, pressed );
        }

        // A click on another monitor while something was open there moves the toolbar at once, closing what was open.
        if ( ClickedElsewhere( pressed ) is { } chosen )
        {
            _following = null;

            return chosen;
        }

        if ( held )
        {
            _pressedOn ??= pointed == Toolbar ? null : pointed;
            _following = null;

            return null;
        }

        var clicked = _pressedOn;
        _pressedOn = null;
        if ( !MayFollowTo( pointed, motions ) )
        {
            _following = null;

            return null;
        }

        if ( clicked == pointed || HasRestedOn( pointed ) || controller.PresentsWithPointer )
        {
            _following = null;

            return pointed;
        }

        if ( _following?.Host != pointed )
        {
            _following = (pointed, time.GetTimestamp( ));
        }

        return null;
    }

    /// <summary>Where Next or Previous monitor moves the toolbar and keyboard across several monitors: left to right, then down, and around.</summary>
    public THost Beside( bool next )
    {
        var ordered = _others
            .Prepend( Toolbar )
            .OrderBy( host => host.Origin.X )
            .ThenBy( host => host.Origin.Y )
            .ToArray( );

        var current = Array.IndexOf( ordered, Toolbar );

        return ordered[(current + (next ? 1 : ordered.Length - 1)) % ordered.Length];
    }

    /// <summary>Next or Previous monitor moved the toolbar after <paramref name="motions"/> moves of the pointer; it stays until the pointer moves.</summary>
    public void KeepUntilPointerMoves( long motions ) => _motionsAtMove = motions;

    /// <summary>How long until a pointer that arrived at <paramref name="since"/> has rested long enough.</summary>
    private TimeSpan RestLeft( long since )
    {
        var left = FollowRest - time.GetElapsedTime( since );

        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    /// <summary>
    /// The pointer is on another monitor taking part, it has moved since Next or Previous monitor chose one, and nothing under way ties the
    /// toolbar to its monitor.
    /// </summary>
    private bool MayFollowTo( [NotNullWhen( true )] THost? pointed, long motions ) => pointed is not null &&
                                                                                    pointed != Toolbar &&
                                                                                    motions != _motionsAtMove &&
                                                                                    controller.CanFollowPointer &&
                                                                                    !owner.IsOutputBusy;

    /// <summary>
    /// The other monitor a press went nowhere on, if the toolbar may move there now. Unlike resting the pointer there, a click, finger or pen
    /// tip chooses that monitor, so a zoom or freeze on the toolbar's monitor ends as the toolbar moves, as it does with Next and Previous
    /// monitor; a pen that only comes near moves the toolbar only while nothing holds it.
    /// </summary>
    private THost? ClickedElsewhere( (THost Host, bool Touched)? pressed )
    {
        if ( pressed is not { } press )
        {
            return null;
        }

        return press.Host != Toolbar && !owner.IsOutputBusy && (press.Touched || !controller.IsZoomedOrFrozen) ? press.Host : null;
    }

    /// <summary>The pointer has been on this monitor, with no button held, for <see cref="FollowRest"/>.</summary>
    private bool HasRestedOn( THost host ) =>
        _following is { } following && following.Host == host && time.GetElapsedTime( following.Since ) >= FollowRest;
}
