using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Replay;

/// <summary>
/// Undo all and Redo all step by step, Step undo and Step redo, and Replay drawing in its player. What plays is one <see cref="PlaybackState"/>,
/// which <see cref="Change"/> alone writes.
/// </summary>
internal sealed partial class PlaybackController( InteractionRuntime owner )
{
    internal const string ReplayCommand = "replay_drawing";

    internal const string UndoAllSlowly = "undo_all_delayed";

    internal const string RedoAllSlowly = "redo_all_delayed";

    private PlaybackState _state = PlaybackState.Idle;

    private AppState State => owner.State;

    private UiText UiText => owner.UiText;

    /// <summary>The replay open in its player; none otherwise.</summary>
    internal ReplayPlayer? Replay => _state is ReplayPlayback replay ? replay.Player : null;

    /// <summary>A one-way playback or a replay is under way, so a tick takes its step.</summary>
    internal bool Running => _state is HistoryPlayback or ReplayPlayback;

    /// <summary>Undo all or Redo all step by step, Step undo or Step redo is under way, not a replay.</summary>
    internal bool OneWay => _state is HistoryPlayback;

    private void Change( PlaybackEvent change ) => _state = _state.After( change );

    /// <summary>
    /// Plays the scene's history step by step, with <c>drawing.replayStepMs</c> between steps. Replay drawing shows the drawing as it was
    /// made, from the first step the history holds; Undo all and Redo all step by step take the steps back or bring them back, and Step undo
    /// and Step redo as many of them as <c>drawing.customUndoSteps</c> or <c>drawing.customRedoSteps</c> ask, as far as the history goes. A
    /// fresh key, a click or a wheel turn stops a one-way playback and is taken by doing so; so does another command, hiding the overlay or
    /// leaving the scene. A replay opens its player instead, which stays on its last frame when it ends.
    /// </summary>
    internal Outcome Begin( string command )
    {
        var outcome = PrepareForPlayback( );
        var history = State.Session.Histories[State.Scene.Id];
        if ( command == ReplayCommand )
        {
            return outcome.Combine( BeginReplay( owner.Remembered( OverlayPreference.ReplayFormat ), playing: true ) );
        }

        var total = PlaybackSteps( command, history );
        if ( total == 0 )
        {
            return outcome;
        }

        var playback = new HistoryPlayback( command, State.Scene.Id, State.Clock.After( Step ), 0, total );
        Change( new PlaybackEvent.Began( playback ) );
        State.Notices.Tell( Progress( playback ) );

        return outcome.Combine( Outcome.Consumed );
    }

    /// <summary>Ends what would stand in a playback's way: another playback, text being typed, a drag, and an unfinished polygon or a style preview,
    /// which would take the first step's place.</summary>
    /// <remarks>Settle the touch view first so history and replay snapshots include its saved board position.</remarks>
    private Outcome PrepareForPlayback( )
    {
        var work = InProgress.StylePreview | InProgress.PolygonDraft | InProgress.Text | InProgress.Capture;

        return owner.TouchInput
            .EndForViewCommand( )
            .Combine( Stop( tell: false ) )
            .Combine( owner.EndInProgress( work, "History playback" ) );
    }

    /// <summary>
    /// Replay drawing is a view. Its frames are the scenes the history already holds, the one before its first step and then the one after
    /// each, shown in place of the scene. The session never changes, so an autosave, a shutdown or an edit that lands meanwhile keeps the
    /// whole drawing, and closing it leaves nothing to restore. It opens in its player, playing, or paused on the last frame to choose what to save.
    /// </summary>
    private Outcome BeginReplay( ReplayFormat format, bool playing )
    {
        if ( State.Session.Histories[State.Scene.Id].Undo.IsEmpty )
        {
            return Outcome.Ignored;
        }

        var scope = owner.Remembered( OverlayPreference.ReplayScope );
        var timeline = ReplayTimelineOf( scope );
        if ( timeline.Frames.Length < 2 )
        {
            State.Notices.Tell( UiText.RuntimeNotices.NothingToReplayTheStepsOnlyChangedTheBackground );

            return Outcome.Consumed;
        }

        owner.Publisher.Select( [] );
        var speed = owner.Remembered( OverlayPreference.ReplaySpeed );
        var player = new ReplayPlayer( State.Clock, timeline, scope, format, speed, ReplaySettings );
        player.Choose( OpeningRange( timeline ) );
        Change( new PlaybackEvent.Opened( player ) );
        State.Surfaces.Push( new ReplayBarSurface( owner.Panels, player ) );
        if ( playing )
        {
            player.Play( );
        }
        else
        {
            player.Seek( player.Last );
        }

        ShowReplayFrame( );

        return Outcome.Consumed;
    }

    /// <summary>How many steps a one-way playback takes: all of them, or Step undo's or Step redo's count where the history holds that many.</summary>
    private int PlaybackSteps( string command, SceneHistory history ) => command switch
    {
        UndoAllSlowly => history.Undo.Length,
        RedoAllSlowly => history.Redo.Length,
        CommandNames.CustomUndo => Math.Min( history.Undo.Length, State.Config.Drawing.CustomUndoSteps ),
        _ => Math.Min( history.Redo.Length, State.Config.Drawing.CustomRedoSteps )
    };

    /// <summary>When the next step of a playback is due.</summary>
    internal long? Deadline => _state switch
    {
        HistoryPlayback playback => playback.Due,
        ReplayPlayback replay => replay.Player.Deadline,
        _ => null
    };

    private TimeSpan Step => TimeSpan.FromMilliseconds( State.Config.Drawing.ReplayStepMs );

    /// <summary>
    /// Takes the step that is due. A playback ends after its last step, or when its scene is no longer the one shown or, for a replay, no
    /// longer the scene it began from. A one-way playback, Undo all or Redo all step by step or Step undo or Step redo, also ends at a step
    /// the history refuses, whose refusal the history tells.
    /// </summary>
    internal Outcome Tick( )
    {
        if ( Replay is { } player )
        {
            return TickReplay( player );
        }

        if ( _state is not HistoryPlayback playback || State.Clock.Timestamp < playback.Due )
        {
            return Outcome.Ignored;
        }

        if ( State.Scene.Id != playback.Scene )
        {
            return Stop( );
        }

        var done = playback.Done + 1;
        var outcome = Outcome.Consumed;
        var stepped = Stepped( playback.Backward, ref outcome );
        var next = stepped && done < playback.Total ? playback with { Done = done, Due = State.Clock.After( Step ) } : null;
        Change( next is null ? PlaybackEvent.Stop : new PlaybackEvent.Stepped( next ) );
        if ( next is not null )
        {
            State.Notices.Tell( Progress( next ) );
        }
        else if ( stepped )
        {
            State.Notices.Tell( Finished( playback ) );
        }

        return outcome;
    }

    /// <summary>Stops a playback: a replay shows the drawing again as it is, and a one-way playback stops where it is.</summary>
    internal Outcome Stop( bool tell = true )
    {
        if ( _state is ReplayPlayback )
        {
            return CloseReplay( );
        }

        if ( _state is not HistoryPlayback )
        {
            return Outcome.Ignored;
        }

        Change( PlaybackEvent.Stop );
        if ( tell )
        {
            State.Notices.Tell( UiText.RuntimeNotices.PlaybackStopped );
        }

        return Outcome.Consumed;
    }

    /// <summary>Takes one step of the shown scene's history, and says whether it moved; an empty history or a refused step does not.</summary>
    private bool Stepped( bool backward, ref Outcome outcome )
    {
        var before = Steps( backward );
        if ( before == 0 )
        {
            return false;
        }

        outcome = outcome.Combine( owner.CanvasCommands.HistoryCommand( backward ? CommandNames.Undo : CommandNames.Redo ) );
        var stepped = Steps( backward ) < before;
        if ( stepped && backward )
        {
            owner.Onboarding.Meet( TourGoal.Undo );
        }

        return stepped;
    }

    private int Steps( bool backward )
    {
        var history = State.Session.Histories[State.Scene.Id];

        return (backward ? history.Undo : history.Redo).Length;
    }

    private string Progress( HistoryPlayback playback ) => playback.Command switch
    {
        UndoAllSlowly or CommandNames.CustomUndo => UiText.RuntimeNotices.UndoProgress( playback.Done, playback.Total ),
        _ => UiText.RuntimeNotices.RedoProgress( playback.Done, playback.Total )
    };

    private string Finished( HistoryPlayback playback ) => playback.Command switch
    {
        UndoAllSlowly => UiText.RuntimeNotices.UndoAllFinished,
        CommandNames.CustomUndo => UiText.RuntimeNotices.StepUndoFinished,
        CommandNames.CustomRedo => UiText.RuntimeNotices.StepRedoFinished,
        _ => UiText.RuntimeNotices.RedoAllFinished
    };
}
