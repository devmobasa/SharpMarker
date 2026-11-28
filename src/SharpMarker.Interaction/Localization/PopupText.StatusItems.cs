using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public abstract partial class PopupText
{
    /// <param name="transform">The language's construction-time transform, applied once to each caption.</param>
    /// <param name="statusItems">The language's caption for each <see cref="StatusBarItem"/>.</param>
    protected PopupText( Func<string, string>? transform, IReadOnlyDictionary<StatusBarItem, string> statusItems ) =>
        StatusItems = TextTables.Translate( statusItems, transform );

    public IReadOnlyDictionary<StatusBarItem, string> StatusItems { get; }
}

public sealed partial class EnglishPopupText : PopupText
{
    private static readonly Dictionary<StatusBarItem, string> StatusItemCaptions = new( )
    {
        [StatusBarItem.ActiveOutput] = "Active output",
        [StatusBarItem.SelectionInfo] = "Selection info",
        [StatusBarItem.Board] = "Board",
        [StatusBarItem.Page] = "Page",
        [StatusBarItem.Color] = "Colour",
        [StatusBarItem.Tool] = "Tool",
        [StatusBarItem.Size] = "Size",
        [StatusBarItem.ContextIndicators] = "Context indicators",
        [StatusBarItem.ToolbarHint] = "Toolbar hint",
        [StatusBarItem.Help] = "Help",
        [StatusBarItem.About] = "About"
    };
}
