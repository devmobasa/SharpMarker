using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishTourText : TourText
{
    private static readonly Dictionary<TourStepId, string> TitleCaptions = new( )
    {
        [TourStepId.DrawAndUndo] = "Draw, then undo",
        [TourStepId.ColourAndSize] = "Colour and size",
        [TourStepId.Menus] = "Menus where you point",
        [TourStepId.FindAnything] = "Find anything",
        [TourStepId.HideAndComeBack] = "Hide and come back"
    };

    private static readonly Dictionary<TourGoal, string> GoalCaptions = new( )
    {
        [TourGoal.Draw] = "Draw something",
        [TourGoal.Undo] = "Undo it",
        [TourGoal.Color] = "Change the colour",
        [TourGoal.Size] = "Change the size",
        [TourGoal.Menu] = "Open a menu",
        [TourGoal.Palette] = "Open the command palette",
        [TourGoal.Help] = "Open help",
        [TourGoal.Hide] = "Hide the overlay"
    };

    private static readonly Dictionary<TourStepId, string> BodyCaptions = new( )
    {
        [TourStepId.DrawAndUndo] = "Drag anywhere to draw with the pen; the toolbar holds the other tools. Undo takes the last step back.",
        [TourStepId.Menus] = "Right-click for the menu, with an object's own actions on an object. The middle button opens a ring of tools and colours.",
        [TourStepId.FindAnything] = "The command palette finds any command by name, and help lists every key.",
        [TourStepId.HideAndComeBack] =
            "Escape hides the overlay, and your drawing stays for next time. Replay the tour any time from the command palette."
    };

    private static readonly Dictionary<DiscoveryTip, string> DiscoveryCaptions = new( )
    {
        [DiscoveryTip.Help] = "Find all shortcuts with {0}.",
        [DiscoveryTip.CommandPalette] = "Search commands with {0}.",
        [DiscoveryTip.QuickAccess] = "Try quick-access menus: {0}.",
        [DiscoveryTip.StatusBar] = "Click Board or Page in the status bar to switch boards and pages.",
        [DiscoveryTip.CanvasPopover] = "Open Canvas from More (…) for boards, pages, zoom and advanced controls.",
        [DiscoveryTip.ZoomChip] = "Use the zoom controls, or {0}.",
        [DiscoveryTip.TouchGestures] = "Pinch with two fingers to zoom.",
        [DiscoveryTip.ToolbarHidden] = "{0} shows the hidden toolbar."
    };
}
