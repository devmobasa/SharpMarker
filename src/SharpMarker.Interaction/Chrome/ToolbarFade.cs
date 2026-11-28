using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// The toolbar's idle fade, as Wayscriber's: four seconds after a stroke last began or ended, or after the overlay showed, the toolbar
/// dims to 55% over 300 ms, easing out. It comes back over 150 ms once something holds it, such as the pointer on it or one of its menus
/// open, or a stroke begins. A fade that changes course eases from where it is. With <paramref name="reduced"/> motion it snaps, as Wayscriber's
/// does: the toolbar dims and comes back at once, after the same idle time.
/// </summary>
internal sealed class ToolbarFade( InteractionClock clock, Func<bool> reduced )
{
    internal const float Dimmed = 0.55f;

    private static readonly TimeSpan Idle = TimeSpan.FromSeconds( 4 );

    private static readonly TimeSpan Dim = TimeSpan.FromMilliseconds( 300 );

    private static readonly TimeSpan Restore = TimeSpan.FromMilliseconds( 150 );

    private long _shown = clock.Timestamp;

    private float _from = 1;

    private float _to = 1;

    /// <summary>The fade's timing: its frames stay due until a tick takes them.</summary>
    private readonly Tween _tween = new( clock );

    /// <summary>The overlay shows again: the toolbar is at full strength at once, and the idle time starts over.</summary>
    internal void Show( long now )
    {
        _shown = now;
        _from = 1;
        _to = 1;
        _tween.Turn( now, snapped: true );
    }

    /// <summary>The opacity at <paramref name="now"/>, once the fade has turned toward what the hold and the last stroke ask for.</summary>
    internal float Opacity( long now, long drawn, bool held )
    {
        var target = Target( now, drawn, held );
        if ( target != _to )
        {
            // A snap starts where it ends too, so turning motion back on later finds nothing left to ease.
            var snapped = reduced( );
            _from = snapped ? target : Value( now );
            _to = target;
            _tween.Turn( now, snapped );
        }

        if ( reduced( ) && _from != _to )
        {
            _from = _to;
            _tween.Stop( );
        }

        return Value( now );
    }

    /// <summary>A tick turns the fade if it must, and once it reaches the due frame, asks for the next one or, after the last, none.</summary>
    internal void Tick( long now, long drawn, bool held )
    {
        Opacity( now, drawn, held );
        _tween.Tick( now, Duration );
    }

    /// <summary>The fade's next frame, or when the idle time runs out; at once when the fade must turn; none while it is held or dimmed.</summary>
    internal long? NextDeadline( long now, long drawn, bool held ) => Target( now, drawn, held ) != _to
        ? now
        : _tween.Due ?? (_to == 1 && !held ? clock.After( Math.Max( drawn, _shown ), Idle ) : null);

    private float Target( long now, long drawn, bool held ) => held || clock.Elapsed( Math.Max( drawn, _shown ), now ) < Idle ? 1 : Dimmed;

    private TimeSpan Duration => _to < 1 ? Dim : Restore;

    private float Value( long now )
    {
        if ( _tween.Eased( now, Duration ) is not { } eased || reduced( ) )
        {
            return _to;
        }

        return _from + (_to - _from) * eased;
    }
}
