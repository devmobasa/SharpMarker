using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

/// <summary>A pointer contact under way on the canvas, such as a stroke being drawn, and how near to it chrome may stay.</summary>
/// <param name="Position">Where the contact is, in output coordinates.</param>
/// <param name="Reach">How far around it chrome gets out of the way: the stroke's half width on the output and some room to approach.</param>
public readonly record struct DodgeContact( Point2 Position, float Reach );

/// <summary>
/// Where a piece of floating chrome goes to keep clear of a contact: the shortest move left, right, up or down that takes its rectangle off the
/// square round the contact, never further than off the output, so chrome by an edge tucks out over that edge. It keeps going the way it went
/// while that way is still nearly as short, so it does not flip from side to side as the contact moves. Pure geometry, shared by every chrome
/// that dodges, and by any whose input region must follow it, such as the passthrough chip.
/// </summary>
public static class DodgeGeometry
{
    /// <summary>How much longer than the shortest move the way already taken may be and still be kept.</summary>
    private const float Keep = 24;

    /// <summary>
    /// The move that takes <paramref name="resting"/> clear of <paramref name="contact"/> on an output of <paramref name="output"/>, or none
    /// when it is clear already; <paramref name="previous"/> is the move made before, whose direction is kept while it stays nearly as short.
    /// </summary>
    public static Vector2 Away( Rect2 resting, Size2 output, DodgeContact contact, Vector2 previous = default ) =>
        Away( resting, output, contact, previous, [] );

    internal static Vector2 Away( Rect2 resting, Size2 output, DodgeContact contact, Vector2 previous, IReadOnlyList<Rect2> avoid )
    {
        var zone = new Rect2( contact.Position.X - contact.Reach, contact.Position.Y - contact.Reach, contact.Position.X + contact.Reach,
            contact.Position.Y + contact.Reach );

        if ( resting.IsEmpty || zone.Intersect( resting ) is null )
        {
            return default;
        }

        // Each way stops once the chrome has left the zone, or the output, whichever comes first.
        Span<Vector2> moves =
        [
            new( MathF.Max( zone.Left - resting.Right, -resting.Right ), 0 ),
            new( MathF.Min( zone.Right - resting.Left, output.Width - resting.Left ), 0 ),
            new( 0, MathF.Max( zone.Top - resting.Bottom, -resting.Bottom ) ),
            new( 0, MathF.Min( zone.Bottom - resting.Top, output.Height - resting.Top ) )
        ];

        Vector2? best = null;
        foreach ( var move in moves )
        {
            if ( Clear( resting, move, avoid ) && (best is null || move.Length < best.Value.Length) )
            {
                best = move;
            }
        }

        if ( best is not { } shortest )
        {
            return default;
        }

        foreach ( var move in moves )
        {
            if ( Same( move, previous ) && move.Length <= shortest.Length + Keep && Clear( resting, move, avoid ) )
            {
                return move;
            }
        }

        return shortest;
    }

    private static bool Clear( Rect2 resting, Vector2 move, IReadOnlyList<Rect2> avoid ) => Clear( resting.Translate( move ), avoid );

    internal static bool Clear( Rect2 drawn, IReadOnlyList<Rect2> avoid )
    {
        foreach ( var obstacle in avoid )
        {
            if ( drawn.Intersect( obstacle ) is { IsEmpty: false } )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Whether two moves go the same way, along the same axis and in the same sense.</summary>
    private static bool Same( Vector2 move, Vector2 previous ) => move.X != 0 && MathF.Sign( move.X ) == MathF.Sign( previous.X ) ||
                                                                  move.Y != 0 && MathF.Sign( move.Y ) == MathF.Sign( previous.Y );
}

/// <summary>
/// How a piece of floating chrome slides aside from a contact and back. While a contact is near, the chrome eases to the move
/// <see cref="DodgeGeometry"/> chooses over 140 ms; once the contact has ended, it waits 600 ms and eases home over 220 ms. A slide that
/// changes course eases from where it is. Its offset changes only when it is updated or ticked, so the chrome is drawn and hit at the same place within
/// a frame; its frames are absolute deadlines that hold until a tick takes them, as the toolbar's fade's do.
/// </summary>
public sealed class ChromeDodge( InteractionClock clock )
{
    /// <summary>The current drawn layout obstacles the chrome keeps clear of.</summary>
    internal IReadOnlyList<Rect2> Avoid { get; set; } = [];

    internal static readonly TimeSpan Out = TimeSpan.FromMilliseconds( 140 );

    internal static readonly TimeSpan Home = TimeSpan.FromMilliseconds( 220 );

    /// <summary>How long chrome stays aside once the contact has gone, so it does not jump back between strokes drawn one after another.</summary>
    internal static readonly TimeSpan Linger = TimeSpan.FromMilliseconds( 600 );

    private Vector2 _from;

    private Vector2 _to;

    private long? _released;

    /// <summary>The slide's timing: its frames stay due until a tick takes them.</summary>
    private readonly Tween _tween = new( clock );

    /// <summary>The chrome jumps aside and home instead of sliding, as <c>ui.reducedMotion</c> asks; it still waits its while to go home.</summary>
    public bool Reduced
    {
        get;
        set
        {
            field = value;
            if ( value )
            {
                _from = _to;
                Offset = _to;
                _tween.Stop( );
            }
        }
    }

    /// <summary>Where the chrome is drawn and hit, from where it rests.</summary>
    public Vector2 Offset { get; private set; }

    /// <summary>The chrome is home and nothing is due: no slide, and no return waited for.</summary>
    internal bool Resting => Offset == default && _to == default && _tween.Due is null;

    /// <summary>Puts the chrome home at once, as when dodging is turned off or the overlay hides.</summary>
    internal void Rest( )
    {
        (_from, _to, Offset, _released) = (default, default, default, null);
        _tween.Stop( );
    }

    /// <summary>
    /// Keeps the chrome where it shows while it is pressed, so a control does not slide from under the press that is using it; once let go it
    /// waits its while again before it goes home.
    /// </summary>
    internal void Hold( )
    {
        (_from, _to, _released) = (Offset, Offset, null);
        _tween.Stop( );
    }

    /// <summary>
    /// Follows a contact, or its absence, for chrome resting at <paramref name="resting"/> on an output of <paramref name="output"/>. While a
    /// contact is under way the chrome goes aside when it is near and stays aside, unless where it shows is in the way while its home is not,
    /// when it goes home at once; once the contact has ended it waits 600 ms and goes home. With <paramref name="enabled"/> off the chrome is
    /// home at once.
    /// </summary>
    public void Update( long now, Rect2 resting, Size2 output, DodgeContact? contact, bool enabled = true )
    {
        if ( !enabled )
        {
            Rest( );

            return;
        }

        var target = _to;
        if ( contact is { } near )
        {
            _released = null;
            var away = DodgeGeometry.Away( resting, output, near, _to, Avoid );
            if ( away != default )
            {
                target = away;
            }
            else if ( Offset != default && DodgeGeometry.Away( resting.Translate( Offset ), output, near ) != default )
            {
                target = default;
            }
        }
        else if ( _to != default || Offset != default )
        {
            _released ??= now;
            target = clock.Elapsed( _released.Value, now ) >= Linger ? default : _to;
        }

        if ( target != _to )
        {
            // A jump starts where it ends too, so turning motion back on later finds nothing left to slide.
            _from = Reduced ? target : Value( now );
            _to = target;
            _tween.Turn( now, Reduced );
        }

        Offset = Value( now );
    }

    /// <summary>A tick moves the slide on, and once it reaches the due frame, asks for the next one or, after the last, none.</summary>
    public void Tick( long now, Rect2 resting, Size2 output, DodgeContact? contact, bool enabled = true )
    {
        Update( now, resting, output, contact, enabled );
        _tween.Tick( now, Duration );
    }

    /// <summary>The slide's next frame, or when the chrome goes home once the contact has gone; none while it rests.</summary>
    public long? NextDeadline => _tween.Due ?? (_released is { } released && _to != default ? clock.After( released, Linger ) : null);

    private TimeSpan Duration => _to == default ? Home : Out;

    private Vector2 Value( long now )
    {
        if ( _tween.Eased( now, Duration ) is not { } eased || Reduced )
        {
            return _to;
        }

        return new( _from.X + (_to.X - _from.X) * eased, _from.Y + (_to.Y - _from.Y) * eased );
    }
}
