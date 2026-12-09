using SharpMarker.Interaction.Input;
namespace SharpMarker.Interaction.Recording;

/// <summary>How a recording's save goes.</summary>
internal enum RecordingFinish
{
    /// <summary>A stop: the chrome stays away until the take is saved, as all that shows goes in the video.</summary>
    Stop,

    /// <summary>A recovery of what a crash left: the chrome stays as it was.</summary>
    Recover,

    /// <summary>A start given up on by a hide or a timeout: the chrome is back, and the recorder it began is still being ended.</summary>
    Abandon
}

/// <summary>
/// A screen recording's stage: idle, starting until its first frame, running since then, or finishing. The offer to start is the start
/// card being open while idle, not a stage of its own. A recorder that ends during its start is kept with the start, and how a save goes
/// with the save, so neither outlives its stage. <see cref="After"/> is the only transition: an event that does not apply in a stage leaves
/// the stage as it is.
/// </summary>
internal abstract record RecordingStage
{
    internal static readonly RecordingStage Idle = new IdleRecording( );

    /// <summary>Where the recording has got to, as the commands see it; the idle stage reads as Ready while its start card is open.</summary>
    internal RecordingPhase Phase => this switch
    {
        StartingRecording => RecordingPhase.Starting,
        RunningRecording => RecordingPhase.Recording,
        FinishingRecording => RecordingPhase.Finishing,
        _ => RecordingPhase.Idle
    };

    /// <summary>The chrome stays away, as all that shows goes in the video: from the start through the save of a stop.</summary>
    internal bool HidesChrome => this is StartingRecording or RunningRecording or FinishingRecording { Kind: RecordingFinish.Stop };

    internal RecordingStage After( RecordingEvent change ) => (this, change) switch
    {
        (IdleRecording, RecordingEvent.Started started ) => new StartingRecording( started.Start, false ),
        (StartingRecording starting, RecordingEvent.RecorderEnded ended ) when ended.Start == starting.Start => starting with { RecorderEnded = true },
        (StartingRecording starting, RecordingEvent.FirstFrame frame ) => new RunningRecording( starting.Start, frame.At ),
        (RunningRecording running, RecordingEvent.RecorderEnded ended ) when ended.Start == running.Start => new FinishingRecording( RecordingFinish.Stop ),
        (RunningRecording, RecordingEvent.Stopped ) => new FinishingRecording( RecordingFinish.Stop ),
        (IdleRecording, RecordingEvent.Recovering ) => new FinishingRecording( RecordingFinish.Recover ),
        (IdleRecording, RecordingEvent.Abandoning ) => new FinishingRecording( RecordingFinish.Abandon ),
        (FinishingRecording { Kind: RecordingFinish.Abandon }, RecordingEvent.Abandoned ) => Idle,
        (_, RecordingEvent.Ended ) => Idle,
        _ => this
    };

    private sealed record IdleRecording : RecordingStage;
}

/// <summary>A start under way until its first frame; <see cref="RecorderEnded"/> says its recorder has already ended, so its take is saved at once.</summary>
internal sealed record StartingRecording( OperationId Start, bool RecorderEnded ) : RecordingStage;

/// <summary>A recording running since its first frame, at <see cref="Since"/>.</summary>
internal sealed record RunningRecording( OperationId Start, long Since ) : RecordingStage;

/// <summary>A take being saved, recovered, or a recorder given up on being ended; no other recording starts meanwhile.</summary>
internal sealed record FinishingRecording( RecordingFinish Kind ) : RecordingStage;

/// <summary>What happens to a screen recording.</summary>
internal abstract record RecordingEvent
{
    internal static readonly RecordingEvent Stop = new Stopped( );

    internal static readonly RecordingEvent Recover = new Recovering( );

    internal static readonly RecordingEvent Abandon = new Abandoning( );

    internal static readonly RecordingEvent AbandonEnded = new Abandoned( );

    internal static readonly RecordingEvent Over = new Ended( );

    /// <summary>The start was admitted, as the operation <see cref="Start"/>.</summary>
    internal sealed record Started( OperationId Start ) : RecordingEvent;

    /// <summary>The recorder of the recording begun by <see cref="Start"/> ended by itself; one of an earlier recording changes nothing.</summary>
    internal sealed record RecorderEnded( OperationId Start ) : RecordingEvent;

    /// <summary>The first frame arrived, at <see cref="At"/>.</summary>
    internal sealed record FirstFrame( long At ) : RecordingEvent;

    /// <summary>The running recording was stopped, to be saved.</summary>
    internal sealed record Stopped : RecordingEvent;

    /// <summary>What a crash left is being recovered.</summary>
    internal sealed record Recovering : RecordingEvent;

    /// <summary>A start given up on has ended, and the recorder it began is still being ended.</summary>
    internal sealed record Abandoning : RecordingEvent;

    /// <summary>The recorder given up on has ended.</summary>
    internal sealed record Abandoned : RecordingEvent;

    /// <summary>Nothing records any more: a start failed, a save completed, or one ran out of time.</summary>
    internal sealed record Ended : RecordingEvent;
}
