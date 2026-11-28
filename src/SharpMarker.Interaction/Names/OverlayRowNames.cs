namespace SharpMarker.Interaction.Names;

/// <summary>
/// The ids and commands of the Settings pane's overlay rows: each feature's row with its "…" button, which opens that feature's Settings
/// section, and the input HUD's grid of places.
/// </summary>
internal static class OverlayRowNames
{
    internal const string InputHudRow = "overlay-row:input-hud";

    internal const string ClickHighlightsRow = "overlay-row:click-highlights";

    internal const string InputHudMore = "overlay-more:input-hud";

    internal const string ClickHighlightsMore = "overlay-more:click-highlights";

    /// <summary>What a row's settings button shows.</summary>
    internal const string More = "…";

    internal const string PlaceHead = "hud-place-head";

    internal const string PlaceCaption = "hud-place-caption";

    internal const string PlaceColumnPrefix = "hud-place-column:";

    internal const string PlaceRowPrefix = "hud-place-row:";

    internal const string PlaceLabelPrefix = "hud-place-label:";

    /// <summary>A cell's id and command, such as "hud-place:TopLeft"; the colon sends it to the toolbar's preferences, so the pane stays open.</summary>
    internal const string PlacePrefix = "hud-place:";
}
