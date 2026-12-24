using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What a generated page borrows from the window that builds it. The window keeps the control registry, the edit and reset paths, the
/// snapshot every refresh shares, the quiet update and the page pane, and remembers the tabs and folded cards across builds; a few pages
/// carry cards of their own among their rows, which the window adds where the page asks.
/// </summary>
/// <param name="Create">The control a setting gets, from the window's registry, with its chrome preview below when it has one.</param>
/// <param name="Changer">The edit a setting's control makes, which the window guards against a report that outlived its control.</param>
/// <param name="EndEdit">The focus left a setting's control, so the value it holds is the one meant.</param>
/// <param name="ResetSetting">A row's reset: its setting back to its default, and the focus to its control.</param>
/// <param name="ResetPage">The page's reset, once confirmed: every setting of the section back to its default.</param>
/// <param name="Snapshot">The snapshot of the draft that every refresh after an edit shares.</param>
/// <param name="Quiet">The window's quiet update, which the page sets while its controls show the draft.</param>
/// <param name="Pane">The page pane, which a tab the person chooses scrolls to its top.</param>
/// <param name="Memory">The tab each tabbed page shows and the cards a person unfolded, kept across builds.</param>
/// <param name="AboveCards">A control shown between a page's tabs and its cards on some of its tabs, as the Drawing page's preview.</param>
/// <param name="AfterCard">Adds what follows a card where the card went, as the Overlay page's Monitors card follows its settings.</param>
/// <param name="Below">Adds what follows a page's cards, given where each card went, as the Session page's saved sessions.</param>
internal sealed record GeneratedPageHost(
    ConfiguratorText Text,
    Func<FieldContext, FieldParts> Create,
    Func<string, string, Action<JsonNode?>> Changer,
    Action EndEdit,
    Action<string, string> ResetSetting,
    Action<string> ResetPage,
    Func<ConfigSnapshot> Snapshot,
    QuietUpdate Quiet,
    ScrollViewer Pane,
    PageMemory Memory,
    Func<string, (Control View, string[] Tabs)?> AboveCards,
    Action<string, string, StackPanel> AfterCard,
    Action<string, StackPanel, Func<string, StackPanel>> Below,
    Func<string, string, bool>? IncludeSetting = null,
    Func<string, string>? DescribeSection = null,
    Func<string, string, JsonNode?, string?>? DescribeSetting = null );

/// <summary>What a person chose on the generated pages that a rebuild keeps, as a language switch rebuilds them.</summary>
internal sealed class PageMemory
{
    /// <summary>The tab each tabbed page shows, while the window is open.</summary>
    internal Dictionary<string, string> ChosenTabs { get; } = new( StringComparer.Ordinal );

    /// <summary>The folded cards a person unfolded, which stay unfolded when their page is built again.</summary>
    internal HashSet<(string Section, string Group)> UnfoldedCards { get; } = [];
}
