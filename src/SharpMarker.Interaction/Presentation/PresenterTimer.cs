using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Presentation;

/// <summary>How the time left reads: as usual, in the last minute, or over.</summary>
public enum TimerPhase
{
    Counting, LastMinute, Over
}

/// <summary>
/// A countdown for talks, kept on the owner thread from the model clock. It is no part of the session or its history, and it keeps time while the overlay is
/// hidden or another page shows, as what it holds is when it started, not what it last showed.
/// </summary>
internal sealed class PresenterTimer( InteractionClock clock )
{
    private const int SecondsPerMinute = 60;

    private const int SecondsPerHour = 3600;

    private TimeSpan _banked;

    private long? _running;

    /// <summary>When the reading next changes. It stays as it is once due, so the owner loop sees it is due and sends the tick that moves it on.</summary>
    private long? _due;

    internal TimeSpan Length { get; private set; }

    internal bool Shown { get; private set; }

    internal bool Running => _running is not null;

    /// <summary>Whether it has run since it was last reset.</summary>
    internal bool Started => Running || _banked > TimeSpan.Zero;

    private TimeSpan Elapsed => _running is { } start ? _banked + clock.Elapsed( start, clock.Timestamp ) : _banked;

    /// <summary>What the chip shows: whole seconds left, rounded up so a timer starts on its full length, or over.</summary>
    internal (int Seconds, TimerPhase Phase) Reading
    {
        get
        {
            var left = (Length - Elapsed).TotalSeconds;
            if ( left <= 0 )
            {
                return (( int ) Math.Min( -left, int.MaxValue ), TimerPhase.Over);
            }

            var seconds = ( int ) Math.Ceiling( left );

            return (seconds, seconds <= SecondsPerMinute ? TimerPhase.LastMinute : TimerPhase.Counting);
        }
    }

    /// <summary>When the reading next changes; none while paused or not shown, so a timer nobody sees wakes nothing.</summary>
    internal long? NextChange => Shown ? _due : null;

    internal void Show( )
    {
        Shown = true;
        ScheduleNext( );
    }

    /// <summary>A tick at or past the deadline moves it on to the next whole second.</summary>
    internal void Tick( long now )
    {
        if ( _due <= now )
        {
            ScheduleNext( );
        }
    }

    private void ScheduleNext( )
    {
        if ( _running is not { } start )
        {
            _due = null;

            return;
        }

        var next = TimeSpan.FromSeconds( Math.Floor( Elapsed.TotalSeconds ) + 1 );
        _due = clock.After( start, next - _banked );
    }

    internal void Hide( ) => Shown = false;

    internal void Start( )
    {
        _running ??= clock.Timestamp;
        ScheduleNext( );
    }

    internal void Pause( )
    {
        _banked = Elapsed;
        _running = null;
        _due = null;
    }

    /// <summary>Back to the full length, stopped, at <paramref name="length"/>.</summary>
    internal void Reset( TimeSpan length )
    {
        Length = length;
        _banked = TimeSpan.Zero;
        _running = null;
        _due = null;
    }

    internal Action SaveForQuestion( )
    {
        var (length, elapsed, shown, running) = (Length, Elapsed, Shown, Running);

        return ( ) =>
        {
            Reset( length );
            _banked = elapsed;
            Shown = shown;

            if ( running )
            {
                Start( );
            }
        };
    }

    internal static string Format( int seconds, TimerPhase phase )
    {
        var hours = seconds / SecondsPerHour;
        var minutes = seconds % SecondsPerHour / SecondsPerMinute;
        var rest = seconds % SecondsPerMinute;
        var time = hours > 0 ? $"{hours}:{minutes:00}:{rest:00}" : $"{minutes:00}:{rest:00}";

        return phase == TimerPhase.Over ? "+" + time : time;
    }
}
