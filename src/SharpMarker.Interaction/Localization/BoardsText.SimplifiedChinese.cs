namespace SharpMarker.Interaction.Localization;

public sealed partial class BoardsText
{
    public static BoardsText SimplifiedChinese { get; } = new( )
    {
        BoardsAndPages = "画板和页面",
        TypeToFilter = "输入以筛选",
        FilterFormat = "筛选：{0}",
        BoardsPanelKeysHint = "Enter 打开 · Shift+Enter 保持打开 · Tab 画板 · 方向键选择 · F2 重命名 · Delete 删除 · Menu 更多 · Alt+方向键 移动",
        BoardsFooter = "Enter 页面 · Shift+Enter 打开 · Tab 页面 · ↑↓ 浏览 · F2 重命名 · Delete 删除 · Menu 更多 · Alt+↑↓ 移动",
        NewBoard = "新建画板",
        NewPage = "+ 新建页面",
        More = "更多",
        NoBoardsOrPagesMatch = "无匹配画板或页面",
        NoPagesMatch = "无匹配页面",
        CloseBoardsAndPagesFirst = "先关闭画板和页面",
        PageCountNoneFormat = "{1}暂无页面",
        PageCountOneFormat = "{1}{0} 页",
        PageCountManyFormat = "{1}{0} 页",
        PinnedMark = "已固定 · ",
        BadgeFormat = "画板 {0}/{1}：{2} | 页面 {3}/{4}",
        CopyDrag = "复制 · Alt",
        MoveDrag = "移动",
        CopyPageFormat = "将 {0} 复制到 {1}",
        MovePageFormat = "将 {0} 移至 {1} · Alt 复制",
        MoveHereFormat = "将 {0} 移至此处",
        DropOnABoardToMoveItFormat = "将 {0} 放到画板以移入 · Esc 取消",
        DropAmongTheBoardsBesideItEscFormat = "将 {0} 放到相邻画板之间 · Esc 取消",
        CloseTheBoardPeekFirst = "先关闭画板速览",
        AllBoardsAndPages = "所有画板和页面 ↓",
        NoPagesYet = "暂无页面",
        KeyFallback = "按键",
        ClickAPageOrAndEnterEscClose = "点击页面，或按 ←→ 和 Enter · Esc 关闭",
        EnterOrAClickShowsEscCloseFormat = "Enter 或点击显示 {0} · Esc 关闭",
        PointOrToChooseThenLetGoFormat = "指向或按 ←→ 选择，再松开 {0} · Esc 取消",
        LetGoOfToShowEscCancelFormat = "松开 {0} 显示 {1} · Esc 取消"
    };
}
