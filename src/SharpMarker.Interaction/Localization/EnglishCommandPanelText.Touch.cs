namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText : CommandPanelText
{
    private static readonly Dictionary<TouchHelpKey, string> TouchCaptions = new( )
    {
        [TouchHelpKey.TouchpadPinch] = "Touchpad pinch",
        [TouchHelpKey.LongPress] = "Long-press",
        [TouchHelpKey.OpenMenu] = "Open the menu",
        [TouchHelpKey.Title] = "Touch",
        [TouchHelpKey.OneFinger] = "One finger",
        [TouchHelpKey.DrawAndButtons] = "Draws, and taps buttons",
        [TouchHelpKey.MoveAndButtons] = "Moves the view, and taps buttons",
        [TouchHelpKey.ButtonsOnly] = "Taps buttons",
        [TouchHelpKey.Pinch] = "Pinch",
        [TouchHelpKey.Zoom] = "Zoom",
        [TouchHelpKey.TwoFingerDrag] = "Two-finger drag",
        [TouchHelpKey.MoveViewOrBoard] = "Move the view; on a board, move the board",
        [TouchHelpKey.TwoFingerTap] = "Two-finger tap",
        [TouchHelpKey.ThreeFingerTap] = "Three-finger tap",
        [TouchHelpKey.EnableGestures] = "Turn on Two-finger gestures in Settings › Drawing › Tablet and touch to pinch, move and tap."
    };
}
