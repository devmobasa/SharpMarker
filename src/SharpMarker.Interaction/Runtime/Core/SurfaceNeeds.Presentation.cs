using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;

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

/// <summary>A screen recording's start, its stop and how long it has run.</summary>
internal interface IRecordingControls
{
    Outcome StartRecording( );

    Outcome CancelRecording( );

    Outcome StopRecording( );

    /// <summary>How long the recording has run; nothing outside a running recording, which alone shows its mark.</summary>
    TimeSpan RecordingElapsed { get; }
}

/// <summary>The presenter timer and whether an open surface hides the presentation chrome.</summary>
internal interface IPresenterTimer
{
    PresenterTimer Timer { get; }

    bool HidesPresentation { get; }
}

/// <summary>The input HUD's chips and its options as shown.</summary>
internal interface IInputHudChrome
{
    InputHud InputHud { get; }

    InputHudConfig InputHudConfig { get; }
}

/// <summary>Whether passthrough lets input reach the desktop, what its drawing was asked to do and where its chip is.</summary>
internal interface IPassthroughChrome
{
    /// <summary>Passthrough lets input reach the desktop; only its chip takes pointer input.</summary>
    bool Passthrough { get; }

    /// <summary>What passthrough's drawing was asked to do, for the chip's label and button.</summary>
    DrawRequest Drawing { get; }

    /// <summary>Where passthrough's chip is and how it shows.</summary>
    PassthroughLayout PassthroughLayout { get; }
}
