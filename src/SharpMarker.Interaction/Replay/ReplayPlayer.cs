using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Replay;

/// <summary>
/// Replay drawing as a view with a player: a page's frames, the place shown, the range chosen and whether it plays. It never touches the session, so an
/// autosave, a shutdown or an edit that lands meanwhile keeps the whole drawing, and closing it leaves nothing to restore.
/// </summary>
internal sealed class ReplayPlayer( InteractionClock clock, ReplayTimeline timeline, ReplayScope scope, ReplayFormat format, ReplaySpeed speed,
    ReplaySettings settings )
{
    /// <summary>How often a growing stroke repaints, which is about as often as a video frame.</summary>
    private static readonly TimeSpan RepaintInterval = TimeSpan.FromMilliseconds( 33 );

    /// <summary>How far before and after a page change a fade reaches, half a second in all.</summary>
    private static readonly TimeSpan FadeReach = TimeSpan.FromMilliseconds( 250 );

    private ImmutableArray<TimeSpan> _paces;

    private ImmutableArray<int> _kept;

    /// <summary>When the step on the way began, which says how far its strokes have grown.</summary>
    private long _stepStarted;

    /// <summary>When the picture next needs a repaint between frames; none while nothing grows or fades.</summary>
    private long? _repaint;

    /// <summary>Whether the step on the way has a stroke to grow.</summary>
    private bool _grows;

    /// <summary>Where in the kept frames the replay is, while it plays.</summary>
    private int _place;

    internal ReplayTimeline Timeline { get; private set; } = timeline;

    internal ReplayScope Scope { get; private set; } = scope;

    internal ImmutableArray<Scene> Frames => Timeline.Frames;

    /// <summary>Where each new page starts, from 0 to 1 along the timeline; kept, as the timeline is rebuilt with every frame.</summary>
    internal ImmutableArray<float> PageStartPlaces { get; private set; } = Places( timeline );

    internal int Position { get; private set; }

    internal int First { get; private set; }

    internal int Last { get; private set; } = timeline.Frames.Length - 1;

    internal ReplayRange Range { get; private set; }

    internal ReplayFormat Format { get; set; } = format;

    /// <summary>The save being asked for also puts the file on the clipboard; the bar sets it around the save it starts.</summary>
    internal bool CopyOnSave { get; set; }

    internal ReplaySpeed Speed
    {
        get;

        set
        {
            field = value;
            _paces = default;
        }
    } = speed;

    internal ReplaySettings Settings
    {
        get;

        private set
        {
            field = value;
            _paces = default;
        }
    } = settings;

    /// <summary>The sections cut out, in order.</summary>
    internal ImmutableArray<ReplaySpan> Cuts { get; private set; } = [];

    /// <summary>The frame a cut in progress starts from, until a second press says where it ends.</summary>
    internal int? CutStart { get; private set; }

    /// <summary>The frames the range plays, without those cut out.</summary>
    internal ImmutableArray<int> Kept
    {
        get
        {
            if ( _kept.IsDefault )
            {
                _kept = ReplayCuts.Kept( First, Last, Cuts );
            }

            return _kept;
        }
    }

    /// <summary>How long each step of the range lasts; worked out once, as the bar asks for them with every repaint.</summary>
    internal ImmutableArray<TimeSpan> Paces
    {
        get
        {
            if ( _paces.IsDefault )
            {
                _paces = ReplaySpeeds.Paces( Speed, Settings, Timeline.Times, Kept );
            }

            return _paces;
        }
    }

    /// <summary>How long the range takes to play.</summary>
    internal double Seconds => Paces.Sum( pace => pace.TotalSeconds );

    /// <summary>When the next frame shows; none while paused.</summary>
    internal long? Due { get; private set; }

    internal bool Playing => Due is not null;

    internal int Steps => Kept.Length - 1;

    /// <summary>The next deadline: a frame coming due, or sooner something to repaint.</summary>
    internal long? Deadline => Deadlines.Earlier( Due, _repaint );

    /// <summary>Plays on from the place shown, or from the range's start when it has run out or stands outside it.</summary>
    internal void Play( )
    {
        _place = PlayingPlace( );
        Position = Kept[_place];
        Begin( clock.Timestamp );
        Due = clock.After( Paces[_place] );
    }

    private int PlayingPlace( )
    {
        var found = Kept.BinarySearch( Position );
        var place = found < 0 ? ~found : found;

        return place >= Steps ? 0 : place;
    }

    internal void Pause( )
    {
        Due = null;
        _repaint = null;
        _grows = false;
    }

    /// <summary>
    /// Moves on by the frames that have come due, as a fitted pace can be shorter than a repaint; at the end of the range it stops there. True when what shows
    /// changed: another frame, or a stroke or fade that has moved on.
    /// </summary>
    internal bool Advance( long now )
    {
        if ( Due is not { } due )
        {
            return false;
        }

        if ( now < due )
        {
            return Repaints( now );
        }

        var started = due;
        while ( due <= now && _place < Steps )
        {
            started = due;
            _place++;
            if ( _place < Steps )
            {
                due = clock.After( due, Paces[_place] );
            }
        }

        Position = Kept[_place];
        Due = _place < Steps ? due : null;
        _repaint = null;
        _grows = false;
        if ( Playing )
        {
            Begin( started );
        }

        return true;
    }

    /// <summary>The place shown, with any stroke of the step on its way grown as far as the time says.</summary>
    internal Scene Shown( long now )
    {
        if ( !_grows || !Playing )
        {
            return Timeline.Shown[Position];
        }

        return ReplayFrames.Between( Timeline.Shown[Position], Timeline.Shown[Kept[_place + 1]], Share( now ) );
    }

    /// <summary>How much of the picture a page change has faded out, from 0 to 1, peaking as the page changes.</summary>
    internal float Fade( )
    {
        if ( !Playing || Settings.Transition == ReplayPageTransition.HardCut )
        {
            return 0;
        }

        var elapsed = clock.Elapsed( _stepStarted, clock.Timestamp );
        var leaving = EndsPage( _place ) ? FadeShare( Paces[_place] - elapsed ) : 0;
        var arriving = StartsPage( ) ? FadeShare( elapsed ) : 0;

        return MathF.Max( leaving, arriving );
    }

    private static float FadeShare( TimeSpan distance ) => ( float ) Math.Clamp( 1 - distance / FadeReach, 0, 1 );

    private bool EndsPage( int place ) => Frames[Kept[place]].Id != Frames[Kept[place + 1]].Id;

    private bool StartsPage( ) => _place > 0 && EndsPage( _place - 1 );

    private float Share( long now )
    {
        var pace = Paces[_place].TotalSeconds;

        return ( float ) Math.Clamp( clock.Elapsed( _stepStarted, now ).TotalSeconds / pace, 0, 1 );
    }

    private void Begin( long started )
    {
        _stepStarted = started;
        _grows = HasGrowingStroke( );
        _repaint = _grows || HasFade( ) ? clock.After( RepaintInterval ) : null;
    }

    /// <summary>A step across a cut jumps, as growing everything it skips at once would show what was cut.</summary>
    private bool HasGrowingStroke( )
    {
        var next = Kept[_place + 1];
        if ( !Settings.AnimateStrokes || next != Position + 1 )
        {
            return false;
        }

        var shown = Timeline.Shown[Position];

        return !ReferenceEquals( ReplayFrames.Between( shown, Timeline.Shown[next], 1 ), shown );
    }

    private bool HasFade( ) => Settings.Transition != ReplayPageTransition.HardCut && (EndsPage( _place ) || StartsPage( ));

    private bool Repaints( long now )
    {
        if ( _repaint is not { } repaint || now < repaint )
        {
            return false;
        }

        _repaint = clock.After( now, RepaintInterval );

        return true;
    }

    internal void Seek( int index )
    {
        Pause( );
        Position = Math.Clamp( index, 0, Frames.Length - 1 );
    }

    internal void MoveFirst( int index )
    {
        First = Math.Clamp( index, 0, Last - 1 );
        Range = ReplayRange.Custom;
        Changed( );
        Seek( First );
    }

    internal void MoveLast( int index )
    {
        Last = Math.Clamp( index, First + 1, Frames.Length - 1 );
        Range = ReplayRange.Custom;
        Changed( );
        Seek( Last );
    }

    /// <summary>
    /// One press starts a cut at the place shown and the next ends it there, in either order. Pressed on a frame already cut out, it brings that section back.
    /// False if the end is too near the start to leave anything out: the start is kept, so that the end can be moved further on.
    /// </summary>
    internal bool TryCut( )
    {
        if ( ReplayCuts.At( Cuts, Position ) is { } inside )
        {
            CutStart = null;
            Cuts = Cuts.Remove( inside );
        }
        else if ( CutStart is { } start )
        {
            if ( ReplayCuts.AreNeighbours( start, Position ) )
            {
                return false;
            }

            CutStart = null;
            Cuts = ReplayCuts.Add( Cuts, new( Math.Min( start, Position ), Math.Max( start, Position ) ) );
        }
        else
        {
            CutStart = Position;

            return true;
        }

        var playing = Playing;
        Changed( );
        if ( playing )
        {
            Play( );
        }

        return true;
    }

    internal void CancelCut( ) => CutStart = null;

    /// <summary>
    /// Swaps what plays, between a page and its board, on <paramref name="range"/> of it: the range of what played names other frames, so it is
    /// always chosen again with the timeline. Cuts go, as they name frames of what played.
    /// </summary>
    internal void Load( ReplayTimeline next, ReplayScope nextScope, ReplayRange range )
    {
        Timeline = next;
        Scope = nextScope;
        PageStartPlaces = Places( next );
        Cuts = [];
        CutStart = null;
        Choose( range );
    }

    private static ImmutableArray<float> Places( ReplayTimeline timeline )
    {
        var span = ( float ) (timeline.Frames.Length - 1);

        return [.. timeline.PageStarts.Select( start => start / span )];
    }

    /// <summary>Takes new settings, and counts the range again if they change the count it goes by: the bar names the new count, so it must play it.</summary>
    internal void Apply( ReplaySettings next )
    {
        var recount = IsCountChanged( Range, Settings, next );
        Settings = next;
        if ( recount )
        {
            Choose( Range );
        }
    }

    private static bool IsCountChanged( ReplayRange range, ReplaySettings before, ReplaySettings after ) => range switch
    {
        ReplayRange.LastSteps => before.LastSteps != after.LastSteps,
        ReplayRange.LastMinutes => before.LastMinutes != after.LastMinutes,
        _ => false
    };

    internal void Choose( ReplayRange range )
    {
        var span = ReplayRanges.Of( range, Timeline, Settings );
        First = span.First;
        Last = span.Last;
        Range = range;
        Changed( );
        Seek( First );
    }

    private void Changed( )
    {
        _kept = default;
        _paces = default;
    }
}
