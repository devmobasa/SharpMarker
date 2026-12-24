using SharpMarker.Domain;

namespace SharpMarker.Interaction.Localization;

public enum TextFormattingKey
{
    Light, Regular, Medium, Semibold, Bold, Black, Title, Keys, Action, WholeBox
}

public enum MarkdownExportTextKey
{
    Saved, Failed, DurabilityUnconfirmed, Disabled, NamesExhausted, CleanupFailed, Help, PageLabel
}

public enum MarkdownTextKey
{
    Empty, CopiedOne, CopiedMany, Help
}

public enum MonitorSwitchTextKey
{
    MultiMonitorOn, MultiMonitorOff, SeveralMonitorsOnNextShow, SeveralMonitorsOffNextShow,
    PagePerMonitorOn, PagePerMonitorOff, PagePerMonitorPrerequisite, NeedsASecondMonitor,
    OneMonitorAtATime, AcrossSelectedMonitors, AppliesNextTime
}

public enum CanvasPasteTextKey
{
    Empty, Unusable, TextLimit, NoteLimit, PasteHelp, NotesHelp
}

public enum TextListKey
{
    NoText, TooLong, TypingHelp, ContinuationHelp, ToggleHelp
}

public enum TouchHelpKey
{
    Title, OneFinger, DrawAndButtons, MoveAndButtons, ButtonsOnly, Pinch, Zoom, TwoFingerDrag, MoveViewOrBoard, TwoFingerTap, ThreeFingerTap,
    EnableGestures, TouchpadPinch, LongPress, OpenMenu
}

internal static class TextWeightLabels
{
    internal static string WeightName( this CommandPanelText text, int weight ) => text.Formatting[WeightKey( weight )];

    private static TextFormattingKey WeightKey( int weight ) => weight switch
    {
        TextFormatting.Light => TextFormattingKey.Light,
        TextFormatting.Regular => TextFormattingKey.Regular,
        TextFormatting.Medium => TextFormattingKey.Medium,
        TextFormatting.Semibold => TextFormattingKey.Semibold,
        TextFormatting.Bold => TextFormattingKey.Bold,
        TextFormatting.Black => TextFormattingKey.Black,
        _ => throw new ArgumentOutOfRangeException( nameof( weight ) )
    };
}
