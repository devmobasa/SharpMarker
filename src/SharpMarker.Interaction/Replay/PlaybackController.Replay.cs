using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Replay;

internal sealed partial class PlaybackController
{
    private ReplaySettings ReplaySettings
    {
        get
        {
            var drawing = State.Config.Drawing;

            var still = State.Config.Ui.MotionReduced;
            var transition = still ? ReplayPageTransition.HardCut : drawing.ReplayPageTransition;

            return new( Step, drawing.ReplayPacing, drawing.ReplayLastSteps, drawing.ReplayLastMinutes, drawing.ReplayAnimateStrokes && !still, transition );
        }
    }

    internal Outcome OpenReplay( ReplayFormat format )
    {
        var outcome = PrepareForPlayback( );

        return outcome
            .Combine( BeginReplay( format, playing: false ) )
            .Combine( owner.RememberOverlay( OverlayPreference.ReplayFormat, format ) );
    }

    private ReplayTimeline ReplayTimelineOf( ReplayScope scope )
    {
        var timeline = HistoryOf( scope );

        return timeline with { Shown = ReplayFrames.Covered( timeline.Frames, State.Kinds, State.ShapeContext ) };
    }

    private ReplayTimeline HistoryOf( ReplayScope scope )
    {
        if ( scope == ReplayScope.Board )
        {
            return ReplayFrames.OfBoard( State.Session, State.Scene.Board, State.Kinds );
        }

        return ReplayFrames.Of( State.Session.Histories[State.Scene.Id], State.Scene.Background, State.Kinds );
    }

    /// <summary>A page with marks opens on them, as they were set for this. Otherwise the range last chosen, where the page has anything for it.</summary>
    private ReplayRange OpeningRange( ReplayTimeline timeline )
    {
        if ( ReplayRanges.Has( ReplayRange.BetweenMarks, timeline ) )
        {
            return ReplayRange.BetweenMarks;
        }

        var remembered = owner.Remembered( OverlayPreference.ReplayRange );

        return ReplayRanges.Has( remembered, timeline ) ? remembered : ReplayRange.Everything;
    }

    private void ShowReplayFrame( )
    {
        if ( Replay is { } player )
        {
            State.Replay = (State.Scene, player.Shown( State.Clock.Timestamp ));
        }
    }

    private Outcome TickReplay( ReplayPlayer player )
    {
        if ( !ReferenceEquals( State.Replay?.Source, State.Scene ) )
        {
            return Stop( );
        }

        if ( !player.Advance( State.Clock.Timestamp ) )
        {
            return Outcome.Ignored;
        }

        ShowReplayFrame( );

        return Outcome.Consumed;
    }

    private Outcome CloseReplay( )
    {
        Change( PlaybackEvent.Stop );
        State.Replay = null;
        State.Surfaces.Remove( new( ReplayBarSurface.Name ) );

        return Outcome.Consumed;
    }

    internal void PlayOrPauseReplay( )
    {
        if ( Replay is not { } player )
        {
            return;
        }

        if ( player.Playing )
        {
            player.Pause( );
        }
        else
        {
            player.Play( );
        }

        ShowReplayFrame( );
    }

    internal void ShowReplayPlace( int index )
    {
        Replay?.Seek( index );
        ShowReplayFrame( );
    }

    internal void MoveReplayStart( int index )
    {
        Replay?.MoveFirst( index );
        ShowReplayFrame( );
    }

    internal void MoveReplayEnd( int index )
    {
        Replay?.MoveLast( index );
        ShowReplayFrame( );
    }

    internal void CutReplay( )
    {
        if ( Replay?.TryCut( ) == false )
        {
            State.Notices.Tell( UiText.RuntimeNotices.ACutNeedsTwoSteps );

            return;
        }

        ShowReplayFrame( );
    }

    internal void CancelReplayCut( ) => Replay?.CancelCut( );

    /// <summary>A range chosen while playing plays. Custom only names what the handles did, so choosing it changes nothing.</summary>
    internal Outcome ChooseReplayRange( ReplayRange range )
    {
        if ( Replay is not { } player || range == ReplayRange.Custom )
        {
            return Outcome.Consumed;
        }

        var playing = player.Playing;
        player.Choose( range );
        if ( playing )
        {
            player.Play( );
        }

        ShowReplayFrame( );

        return owner.RememberOverlay( OverlayPreference.ReplayRange, range );
    }

    internal Outcome ChooseReplayFormat( ReplayFormat format )
    {
        if ( Replay is { } player )
        {
            player.Format = format;
        }

        return owner.RememberOverlay( OverlayPreference.ReplayFormat, format );
    }

    /// <summary>An option under the bar's More: a setting, applied to the open replay and kept.</summary>
    internal Outcome ChangeReplayOptions( DrawingConfig drawing )
    {
        State.Config = State.Config with { Drawing = drawing };
        RefreshReplaySettings( );

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }

    /// <summary>Brings an open replay up to the settings, which an option, a reload or the desktop's reduced motion can change while it plays.</summary>
    internal void RefreshReplaySettings( )
    {
        if ( Replay is not { } player || player.Settings == ReplaySettings )
        {
            return;
        }

        var playing = player.Playing;
        player.Apply( ReplaySettings );
        if ( playing )
        {
            player.Play( );
        }

        ShowReplayFrame( );
    }

    /// <summary>Swaps between the page and its board, on the range last chosen where the new one has anything for it.</summary>
    internal Outcome ChooseReplayScope( ReplayScope scope )
    {
        if ( Replay is { } player && player.Scope != scope && ReplayTimelineOf( scope ) is { Frames.Length: >= 2 } timeline )
        {
            var playing = player.Playing;
            player.Load( timeline, scope, OpeningRange( timeline ) );
            if ( playing )
            {
                player.Play( );
            }

            ShowReplayFrame( );
        }

        return owner.RememberOverlay( OverlayPreference.ReplayScope, scope );
    }

    /// <summary>A speed chosen while playing starts with the next step.</summary>
    internal Outcome ChooseReplaySpeed( ReplaySpeed speed )
    {
        if ( Replay is { } player )
        {
            player.Speed = speed;
            if ( player.Playing )
            {
                player.Play( );
            }
        }

        return owner.RememberOverlay( OverlayPreference.ReplaySpeed, speed );
    }

    /// <summary>Sets or clears the page's marks. It only says so: a mark leaves nothing on the page, and shows on the player's timeline.</summary>
    internal Outcome MarkReplay( string command )
    {
        var id = State.Scene.Id;
        var (session, notice) = command switch
        {
            CommandNames.MarkReplayStart => (ReplayMarks.SetStart( State.Session, id ), UiText.RuntimeNotices.ReplayStartMarked),
            CommandNames.MarkReplayEnd => (ReplayMarks.SetEnd( State.Session, id ), UiText.RuntimeNotices.ReplayEndMarked),
            _ => (ReplayMarks.Clear( State.Session, id ), UiText.RuntimeNotices.ReplayMarksCleared)
        };

        if ( owner.Publisher.Publish( session ) )
        {
            State.Notices.Tell( notice );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// A click outside the bar closes the replay and is taken by doing so, unless a menu is open, which that click closes instead. A wheel turn is taken too,
    /// as the view must stay, unless it is over a menu, which scrolls.
    /// </summary>
    internal bool GuardsReplayInput( InputEvent input )
    {
        if ( Replay is null )
        {
            return false;
        }

        if ( input is Scrolled scroll )
        {
            return !IsOverReplayMenu( scroll.Position );
        }

        if ( input is not PointerButton { Pressed: true } press || IsReplayChrome( press.Position ) )
        {
            return false;
        }

        return true;
    }

    internal Outcome? ReplayInput( InputEvent input )
    {
        if ( !GuardsReplayInput( input ) )
        {
            return null;
        }

        return input is Scrolled ? Outcome.Consumed : Stop( );
    }

    private bool IsOverReplayMenu( Point2 point ) => State
        .Surfaces.Items
        .Any( surface => surface is ToolbarPopupSurface && surface.Contains( SurfaceCoordinates.Local( surface, point ) ) );

    private bool IsReplayChrome( Point2 point ) => State
        .Surfaces.Items
        .Any( surface => surface is ToolbarPopupSurface || surface is ReplayBarSurface && surface.Contains( point ) );
}
