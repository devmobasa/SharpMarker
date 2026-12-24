using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from page and board commands.</summary>
public sealed partial class SceneNoticesText
{
    public required string CanvasPositionReset { get; init; }

    public required string NoRecentBoard { get; init; }

    public required string NoOtherBoardOpens { get; init; }

    public required string ThatChangeCouldNotBeMade { get; init; }

    public required string NameThePageEnterSavesEscapeCancels { get; init; }

    public required string EnterANameEnterSavesEscapeCancels { get; init; }

    public required string SceneChanged { get; init; }

    public required string NameTheBoardEnterSavesEscapeCancels { get; init; }

    public required string GoLive { get; init; }

    public required string BackToLiveScreenBlursWait { get; init; }

    public required string BackToTheLiveScreen { get; init; }

    public required string UnpinFormat { get; init; }

    public required string PinFormat { get; init; }

    public required string NoBoardFormat { get; init; }

    public required string BoardDeletedFormat { get; init; }

    public required string RestoredFormat { get; init; }

    public required string BoardDuplicatedFormat { get; init; }

    public required string PageDeletedFormat { get; init; }

    public required string MovedToFormat { get; init; }

    public required string CopiedToFormat { get; init; }

    public required string NoBoardShowingTheLiveDesktopFormat { get; init; }

    public string PinnedBoard( string name, bool pinned ) =>
        string.Format( CultureInfo.InvariantCulture, pinned ? UnpinFormat : PinFormat, name );

    public string NoBoard( int slot ) =>
        string.Format( CultureInfo.InvariantCulture, NoBoardFormat, slot );

    public string BoardDeleted( string name ) =>
        string.Format( CultureInfo.InvariantCulture, BoardDeletedFormat, name );

    public string Restored( string name ) =>
        string.Format( CultureInfo.InvariantCulture, RestoredFormat, name );

    public string BoardDuplicated( string name ) =>
        string.Format( CultureInfo.InvariantCulture, BoardDuplicatedFormat, name );

    public string PageDeleted( string name ) =>
        string.Format( CultureInfo.InvariantCulture, PageDeletedFormat, name );

    public string MovedTo( string name, string? target ) =>
        string.Format( CultureInfo.InvariantCulture, MovedToFormat, name, target );

    public string CopiedTo( string name, string? target ) =>
        string.Format( CultureInfo.InvariantCulture, CopiedToFormat, name, target );

    public string NoBoardShowingTheLiveDesktop( string id ) =>
        string.Format( CultureInfo.InvariantCulture, NoBoardShowingTheLiveDesktopFormat, id );

    public static SceneNoticesText English { get; } = new( )
    {
        UnpinFormat = "Unpinned {0}",
        PinFormat = "Pinned {0}",
        NoBoardFormat = "No board {0}",
        BoardDeletedFormat = "Board deleted: {0}",
        RestoredFormat = "Restored {0}",
        BoardDuplicatedFormat = "Board duplicated: {0}",
        PageDeletedFormat = "Page deleted: {0}",
        MovedToFormat = "Moved {0} to {1}",
        CopiedToFormat = "Copied {0} to {1}",
        NoBoardShowingTheLiveDesktopFormat = "No board {0}; showing the live desktop",
        CanvasPositionReset = "Canvas position reset",
        NoRecentBoard = "No recent board",
        NoOtherBoardOpens = "No other board opens",
        ThatChangeCouldNotBeMade = "That change could not be made",
        NameThePageEnterSavesEscapeCancels = "Name the page; Enter saves, Escape cancels.",
        EnterANameEnterSavesEscapeCancels = "Enter a name; Enter saves, Escape cancels.",
        SceneChanged = "Scene changed",
        NameTheBoardEnterSavesEscapeCancels = "Name the board; Enter saves, Escape cancels.",
        GoLive = "Go live",
        BackToLiveScreenBlursWait = "Back to the live screen · blurs wait for the next freeze",
        BackToTheLiveScreen = "Back to the live screen"
    };

    public static SceneNoticesText SimplifiedChinese { get; } = new( )
    {
        UnpinFormat = "已取消固定 {0}",
        PinFormat = "已固定 {0}",
        NoBoardFormat = "没有编号为 {0} 的画板",
        BoardDeletedFormat = "已删除画板：{0}",
        RestoredFormat = "已恢复 {0}",
        BoardDuplicatedFormat = "已创建画板副本：{0}",
        PageDeletedFormat = "已删除页面：{0}",
        MovedToFormat = "已将 {0} 移至 {1}",
        CopiedToFormat = "已将 {0} 复制到 {1}",
        NoBoardShowingTheLiveDesktopFormat = "没有编号为 {0} 的画板；正在显示实时桌面",
        CanvasPositionReset = "画布位置已重置",
        NoRecentBoard = "没有最近使用的画板",
        NoOtherBoardOpens = "没有其他可打开的画板",
        ThatChangeCouldNotBeMade = "无法进行此更改",
        NameThePageEnterSavesEscapeCancels = "为页面命名；按 Enter 保存，按 Escape 取消。",
        EnterANameEnterSavesEscapeCancels = "输入名称；按 Enter 保存，按 Escape 取消。",
        SceneChanged = "页面已更改",
        NameTheBoardEnterSavesEscapeCancels = "为画板命名；按 Enter 保存，按 Escape 取消。",
        GoLive = "恢复实时画面",
        BackToLiveScreenBlursWait = "已返回实时屏幕 · 模糊效果等待下次冻结",
        BackToTheLiveScreen = "已返回实时屏幕"
    };
}
