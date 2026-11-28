namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText
{
    private static readonly IReadOnlyDictionary<TextFormattingKey, string> FormattingCaptions = new Dictionary<TextFormattingKey, string>
    {
        [TextFormattingKey.Light] = "Light",
        [TextFormattingKey.Regular] = "Regular",
        [TextFormattingKey.Medium] = "Medium",
        [TextFormattingKey.Semibold] = "Semibold",
        [TextFormattingKey.Bold] = "Bold",
        [TextFormattingKey.Black] = "Black",
        [TextFormattingKey.Title] = "Text",
        [TextFormattingKey.Keys] = "Ctrl+B / Ctrl+I while typing",
        [TextFormattingKey.Action] = "Bold / italic",
        [TextFormattingKey.WholeBox] = "Style applies to the whole text box."
    };
}
