namespace SharpMarker.Interaction.Localization;

/// <summary>The board editor's fields, choices and messages.</summary>
public sealed partial class BoardEditorText
{
    public required string ThisSessionSBoard { get; init; }

    public required string Name { get; init; }

    public required string RenameTheBoard { get; init; }

    public required string LiveDesktopBoardStaysClear { get; init; }

    public required string PinnedToTheTop { get; init; }

    public required string SaveItsPages { get; init; }

    public required string Cancel { get; init; }

    public required string Done { get; init; }

    public required string ColourHeading { get; init; }

    public required string ClearTheLiveDesktopShowsThrough { get; init; }

    public required string Custom { get; init; }

    public required string ChooseAnyColour { get; init; }

    public required string PaperHeading { get; init; }

    public required string Spacing { get; init; }

    public required string ClearBoardHidesItsPaper { get; init; }

    public required string PenHeading { get; init; }

    public required string Pen { get; init; }

    public required string KeepMine { get; init; }

    public required string KeepTheColourYouHave { get; init; }

    public required string ThisColour { get; init; }

    public required string GiveThePenAColourOfTheBoardS { get; init; }

    public required string Contrast { get; init; }

    public required string BlackOnALightBoardWhiteOnADark { get; init; }

    public required string Colour { get; init; }

    public required string RenameHint { get; init; }

    public static BoardEditorText English { get; } = new( )
    {
        RenameHint = "Name the board; Enter keeps it, Escape cancels.",
        ThisSessionSBoard = "This session's board",
        Name = "Name",
        RenameTheBoard = "Rename the board",
        LiveDesktopBoardStaysClear = "The live desktop's board stays clear, without paper.",
        PinnedToTheTop = "Pinned to the top",
        SaveItsPages = "Save its pages",
        Cancel = "Cancel",
        Done = "Done",
        ColourHeading = "Colour",
        ClearTheLiveDesktopShowsThrough = "Clear: the live desktop shows through",
        Custom = "Custom…",
        ChooseAnyColour = "Choose any colour",
        PaperHeading = "Paper",
        Spacing = "Spacing",
        ClearBoardHidesItsPaper = "A clear board keeps its paper but does not show it.",
        PenHeading = "Pen",
        Pen = "Pen",
        KeepMine = "Keep mine",
        KeepTheColourYouHave = "Keep the colour you have",
        ThisColour = "This colour",
        GiveThePenAColourOfTheBoardS = "Give the pen a colour of the board's",
        Contrast = "Contrast",
        BlackOnALightBoardWhiteOnADark = "Black on a light board, white on a dark one",
        Colour = "Colour"
    };

    public static BoardEditorText SimplifiedChinese { get; } = new( )
    {
        RenameHint = "输入画板名称；Enter 保留，Escape 取消。",
        ThisSessionSBoard = "此会话的画板",
        Name = "名称",
        RenameTheBoard = "重命名画板",
        LiveDesktopBoardStaysClear = "实时桌面的画板保持透明，不显示纸张。",
        PinnedToTheTop = "已固定到顶部",
        SaveItsPages = "保存其页面",
        Cancel = "取消",
        Done = "完成",
        ColourHeading = "颜色",
        ClearTheLiveDesktopShowsThrough = "透明：显示实时桌面",
        Custom = "自定义…",
        ChooseAnyColour = "选择任意颜色",
        PaperHeading = "纸张",
        Spacing = "间距",
        ClearBoardHidesItsPaper = "透明画板保留纸张，但不显示。",
        PenHeading = "画笔",
        Pen = "画笔",
        KeepMine = "保留当前",
        KeepTheColourYouHave = "保留当前颜色",
        ThisColour = "此颜色",
        GiveThePenAColourOfTheBoardS = "为画笔使用画板颜色",
        Contrast = "对比",
        BlackOnALightBoardWhiteOnADark = "浅色画板用黑色，深色画板用白色",
        Colour = "颜色"
    };
}
