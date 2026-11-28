namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The queries the palette's search baselines record: the existing search tests' words, the Help and palette goldens' words, American
/// spellings, modifier queries, white space, punctuation, exact board and page names, the typo and abbreviation examples of close
/// matches, and Chinese words.
/// </summary>
internal static class PaletteSearchQueries
{
    internal static readonly string[] All =
    [
        "", "   ", "line", "save", "undo", "pen", "board", "width", "status", "hide", "status bar", "rectangle tool", "highlighter tool",
        "color", "colour", "center", "behavior", "gray", "ctrl d", "ctrl+z", "shift", "alt e", "...", "?!", "#", "#ff0001", "lecture",
        "Lecture board", "Undo", "Sketches", "intro", "Summary", "sans", "mono", "noto", "workshop", "crop review", "several steps",
        "freeze screen", "paste notes", "doctor", "bug report", "update", "cycle", "save preset 3", "language", "locale", "chinese",
        "privacy sanitized", "rectangel", "recatngle", "hihglight", "screnshot", "whitebaord", "rct", "shpen", "rectag", "rectagn",
        "rectagnl", "rect", "rectx", "rectxn", "rectangel tool", "zzzzzznotacommand", "ttte", "画笔", "工具", "形状笔", "长方形", "光笔",
        "放大镜", "界面语言", "中文", "状态", "笔工具", "shape 识别", "pen 颜色"
    ];

    /// <summary>The queries recorded again with one shape selected, when Selection actions lead.</summary>
    internal static readonly string[] WithSelection =
    [
        "", "copy", "delete", "dup", "line", "rectangel", "dupliacte", "cpy", "zzzzzznotacommand"
    ];
}
