using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Replay;

/// <summary>
/// What plays: nothing, a one-way history playback, or a replay open in its player; never both. <see cref="After"/> is its only transition.
/// A playback begins and a replay opens only from Idle, as whatever played is stopped first; a step moves a one-way playback on, and a stop
/// ends either. An event that does not apply in a state leaves the state as it is.
/// </summary>
internal abstract record PlaybackState
{
    internal static readonly PlaybackState Idle = new IdlePlayback( );

    internal PlaybackState After( PlaybackEvent change ) => (this, change) switch
    {
        (IdlePlayback, PlaybackEvent.Began began ) => began.Playback,
        (IdlePlayback, PlaybackEvent.Opened opened ) => new ReplayPlayback( opened.Player ),
        (HistoryPlayback, PlaybackEvent.Stepped stepped ) => stepped.Next,
        (_, PlaybackEvent.Stopped ) => Idle,
        _ => this
    };

    private sealed record IdlePlayback : PlaybackState;
}

/// <summary>A history playback under way: which way it goes, the scene it plays, when the next step is due and how far it has gone.</summary>
internal sealed record HistoryPlayback( string Command, SceneId Scene, long Due, int Done, int Total ) : PlaybackState
{
    internal bool Backward => Command is PlaybackController.UndoAllSlowly or CommandNames.CustomUndo;
}

/// <summary>A replay open in its player, which shows the history's frames in place of the scene.</summary>
internal sealed record ReplayPlayback( ReplayPlayer Player ) : PlaybackState;

/// <summary>What happens to what plays.</summary>
internal abstract record PlaybackEvent
{
    internal static readonly PlaybackEvent Stop = new Stopped( );

    /// <summary>A one-way playback began.</summary>
    internal sealed record Began( HistoryPlayback Playback ) : PlaybackEvent;

    /// <summary>A replay opened in its player.</summary>
    internal sealed record Opened( ReplayPlayer Player ) : PlaybackEvent;

    /// <summary>A one-way playback took a step and goes on as <see cref="Next"/>.</summary>
    internal sealed record Stepped( HistoryPlayback Next ) : PlaybackEvent;

    /// <summary>The playback ended, was stopped, or the replay closed.</summary>
    internal sealed record Stopped : PlaybackEvent;
}
