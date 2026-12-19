namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseBoardEditorText : BoardEditorText
{
    public SimplifiedChineseBoardEditorText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        RenameHint = transform( "输入画板名称；Enter 保留，Escape 取消。" );
        ThisSessionSBoard = transform( "此会话的画板" );
        Name = transform( "名称" );
        RenameTheBoard = transform( "重命名画板" );
        LiveDesktopBoardStaysClear = transform( "实时桌面的画板保持透明，不显示纸张。" );
        PinnedToTheTop = transform( "已固定到顶部" );
        SaveItsPages = transform( "保存其页面" );
        Cancel = transform( "取消" );
        Done = transform( "完成" );
        ColourHeading = transform( "颜色" );
        ClearTheLiveDesktopShowsThrough = transform( "透明：显示实时桌面" );
        Custom = transform( "自定义…" );
        ChooseAnyColour = transform( "选择任意颜色" );
        PaperHeading = transform( "纸张" );
        Spacing = transform( "间距" );
        ClearBoardHidesItsPaper = transform( "透明画板保留纸张，但不显示。" );
        PenHeading = transform( "画笔" );
        Pen = transform( "画笔" );
        KeepMine = transform( "保留当前" );
        KeepTheColourYouHave = transform( "保留当前颜色" );
        ThisColour = transform( "此颜色" );
        GiveThePenAColourOfTheBoardS = transform( "为画笔使用画板颜色" );
        Contrast = transform( "对比" );
        BlackOnALightBoardWhiteOnADark = transform( "浅色画板用黑色，深色画板用白色" );
        Colour = transform( "颜色" );
    }

    public override string ThisSessionSBoard { get; }

    public override string Name { get; }

    public override string RenameTheBoard { get; }

    public override string LiveDesktopBoardStaysClear { get; }

    public override string PinnedToTheTop { get; }

    public override string SaveItsPages { get; }

    public override string Cancel { get; }

    public override string Done { get; }

    public override string ColourHeading { get; }

    public override string ClearTheLiveDesktopShowsThrough { get; }

    public override string Custom { get; }

    public override string ChooseAnyColour { get; }

    public override string PaperHeading { get; }

    public override string Spacing { get; }

    public override string ClearBoardHidesItsPaper { get; }

    public override string PenHeading { get; }

    public override string Pen { get; }

    public override string KeepMine { get; }

    public override string KeepTheColourYouHave { get; }

    public override string ThisColour { get; }

    public override string GiveThePenAColourOfTheBoardS { get; }

    public override string Contrast { get; }

    public override string BlackOnALightBoardWhiteOnADark { get; }

    public override string Colour { get; }
}
