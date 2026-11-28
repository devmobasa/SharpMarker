using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// What the Keybindings page asks about: nothing, a row's recorder, "Find by shortcut", the text editor under a row, the conflict panel or the
/// Hyprland warning under a row, the reset question or the suggested shape keys. The page asks about one thing at a time, so whatever is open
/// ends before the next one opens, and the page takes down what it showed. <see cref="After"/> is the only way to another state.
/// </summary>
internal abstract record KeybindingInteraction
{
    private KeybindingInteraction( )
    {
    }

    /// <summary>Nothing is open.</summary>
    internal sealed record Idle : KeybindingInteraction;

    /// <summary><paramref name="Recorder"/> takes the next chord for <paramref name="Row"/>, whose chips it replaces while it shows.</summary>
    internal sealed record RecordingRow( KeybindingRow Row, KeybindingRecorder Recorder ) : KeybindingInteraction;

    /// <summary>"Find by shortcut": <paramref name="Recorder"/> takes the next chord on the toolbar's Find button.</summary>
    internal sealed record FindingChord( KeybindingRecorder Recorder ) : KeybindingInteraction;

    /// <summary>"Edit as text": <paramref name="Editor"/> shows under <paramref name="Row"/>.</summary>
    internal sealed record EditingText( KeybindingRow Row, KeybindingTextEditor Editor ) : KeybindingInteraction;

    /// <summary>The conflict panel of a pending edit shows under <paramref name="Row"/>.</summary>
    internal sealed record ResolvingConflict( KeybindingRow Row ) : KeybindingInteraction;

    /// <summary>The warning that Hyprland takes a recorded or typed chord first shows under <paramref name="Row"/>.</summary>
    internal sealed record WarningHyprland( KeybindingRow Row ) : KeybindingInteraction;

    /// <summary>The reset question asks whether to reset every shortcut, when <paramref name="All"/>, or the rows shown.</summary>
    internal sealed record AskingReset( bool All ) : KeybindingInteraction;

    /// <summary>The suggested shape keys show, worked out from <paramref name="Source"/>; applying them asks that the draft still is it.</summary>
    internal sealed record SuggestingShapeKeys( AppConfig Source ) : KeybindingInteraction;

    /// <summary>The row that shows the recorder, the editor or a panel, if any.</summary>
    internal KeybindingRow? ActiveRow => this switch
    {
        RecordingRow recording => recording.Row,
        EditingText editing => editing.Row,
        ResolvingConflict resolving => resolving.Row,
        WarningHyprland warning => warning.Row,
        _ => null
    };

    /// <summary>The recorder this state started, if any. It stops by itself before it reports a chord, so it may have stopped already.</summary>
    internal KeybindingRecorder? ActiveRecorder => this switch
    {
        RecordingRow recording => recording.Recorder,
        FindingChord finding => finding.Recorder,
        _ => null
    };

    /// <summary>Whether a recorder listens, which takes every key and the mouse's side buttons before the window sees them.</summary>
    internal bool IsRecording => ActiveRecorder?.IsRecording == true;

    /// <summary>
    /// The state an event leads to. Each event leads to its own state from every state, since what was open ends first; the one exception is
    /// Find pressed while "Find by shortcut" still listens, which stops it instead of starting it again.
    /// </summary>
    internal KeybindingInteraction After( KeybindingInteractionEvent change ) => change switch
    {
        KeybindingInteractionEvent.RecordingStarted started => new RecordingRow( started.Row, started.Recorder ),
        KeybindingInteractionEvent.FindPressed when this is FindingChord { Recorder.IsRecording: true } => new Idle( ),
        KeybindingInteractionEvent.FindPressed pressed => new FindingChord( pressed.Recorder ),
        KeybindingInteractionEvent.TextOpened opened => new EditingText( opened.Row, opened.Editor ),
        KeybindingInteractionEvent.ConflictShown shown => new ResolvingConflict( shown.Row ),
        KeybindingInteractionEvent.HyprlandWarned warned => new WarningHyprland( warned.Row ),
        KeybindingInteractionEvent.ResetAsked asked => new AskingReset( asked.All ),
        KeybindingInteractionEvent.ShapeKeysSuggested suggested => new SuggestingShapeKeys( suggested.Source ),
        KeybindingInteractionEvent.Ended => new Idle( ),
        _ => this
    };
}

/// <summary>What changes what the Keybindings page asks about; <see cref="KeybindingInteraction.After"/> says where each leads.</summary>
internal abstract record KeybindingInteractionEvent
{
    private KeybindingInteractionEvent( )
    {
    }

    /// <summary>The + button or a chip of <paramref name="Row"/> made <paramref name="Recorder"/> for the next chord.</summary>
    internal sealed record RecordingStarted( KeybindingRow Row, KeybindingRecorder Recorder ) : KeybindingInteractionEvent;

    /// <summary>"Find by shortcut" was pressed; <paramref name="Recorder"/> listens unless the press stops a find that still listens.</summary>
    internal sealed record FindPressed( KeybindingRecorder Recorder ) : KeybindingInteractionEvent;

    /// <summary>"Edit as text" opened <paramref name="Editor"/> under <paramref name="Row"/>.</summary>
    internal sealed record TextOpened( KeybindingRow Row, KeybindingTextEditor Editor ) : KeybindingInteractionEvent;

    /// <summary>An edit of <paramref name="Row"/> takes a chord other commands hold, so it waits for a choice in the conflict panel.</summary>
    internal sealed record ConflictShown( KeybindingRow Row ) : KeybindingInteractionEvent;

    /// <summary>A chord recorded or typed for <paramref name="Row"/> is one Hyprland takes first.</summary>
    internal sealed record HyprlandWarned( KeybindingRow Row ) : KeybindingInteractionEvent;

    /// <summary>A reset action asked "Reset N shortcuts?", about every shortcut when <paramref name="All"/>.</summary>
    internal sealed record ResetAsked( bool All ) : KeybindingInteractionEvent;

    /// <summary>"Suggest keys" showed the shape keys it would assign, worked out from <paramref name="Source"/>.</summary>
    internal sealed record ShapeKeysSuggested( AppConfig Source ) : KeybindingInteractionEvent;

    /// <summary>
    /// What was open was answered or cancelled, or the page applied an edit, revealed a row or was left.
    /// </summary>
    internal sealed record Ended : KeybindingInteractionEvent;
}
