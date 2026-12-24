using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The operations' activity list and the buttons on its rows.</summary>
internal interface IActivityRows
{
    ActivityHistory Activity { get; }

    Outcome RunActivityAction( ActivityEntry entry, int button );
}

/// <summary>The replay player's controls.</summary>
internal interface IReplayControls
{
    Outcome StopReplay( );

    void PlayOrPauseReplay( );

    void ShowReplayPlace( int index );

    void MoveReplayStart( int index );

    void MoveReplayEnd( int index );

    void CutReplay( );

    void CancelReplayCut( );
}

/// <summary>A screen recording’s start and cancel actions.</summary>
internal interface IRecordingControls
{
    Outcome StartRecording( );

    Outcome CancelRecording( );
}
