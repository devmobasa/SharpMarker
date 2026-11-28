namespace SharpMarker.Interaction.Localization;

public enum TouchHelpKey
{
    Title, OneFinger, DrawAndButtons, MoveAndButtons, ButtonsOnly, Pinch, Zoom, TwoFingerDrag, MoveViewOrBoard, TwoFingerTap, ThreeFingerTap,
    EnableGestures, TouchpadPinch, LongPress, OpenMenu
}

public abstract partial class CommandPanelText
{
    public IReadOnlyDictionary<TouchHelpKey, string> Touch { get; }
}
