namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseBoardsText : BoardsText
{
    public SimplifiedChineseBoardsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _copyDrag = transform( "复制 · Alt" );
        _moveDrag = transform( "移动" );
        BoardsFooter = transform( "Enter 页面 · Shift+Enter 打开 · Tab 页面 · ↑↓ 浏览 · F2 重命名 · Delete 删除 · Menu 更多 · Alt+↑↓ 移动" );
        NewPage = transform( "+ 新建页面" );
        KeyFallback = transform( "按键" );
        _noPages = transform( "{1}暂无页面" );
        _onePage = transform( "{1}{0} 页" );
        _manyPages = transform( "{1}{0} 页" );
        _pinned = transform( "已固定 · " );
        _badge = transform( "画板 {0}/{1}：{2} | 页面 {3}/{4}" );
        _copyPage = transform( "将 {0} 复制到 {1}" );
        _movePage = transform( "将 {0} 移至 {1} · Alt 复制" );
        _enterOrAClickShowsEscClose = transform( "Enter 或点击显示 {0} · Esc 关闭" );
        _pointOrToChooseThenLetGo = transform( "指向或按 ←→ 选择，再松开 {0} · Esc 取消" );
        _letGoOfToShowEscCancel = transform( "松开 {0} 显示 {1} · Esc 取消" );
        _dropOnABoardToMoveIt = transform( "将 {0} 放到画板以移入 · Esc 取消" );
        _dropAmongTheBoardsBesideItEsc = transform( "将 {0} 放到相邻画板之间 · Esc 取消" );
        _moveHere = transform( "将 {0} 移至此处" );
        _filter = transform( "筛选：{0}" );
        CloseTheBoardPeekFirst = transform( "先关闭画板速览" );
        AllBoardsAndPages = transform( "所有画板和页面 ↓" );
        NoPagesYet = transform( "暂无页面" );
        ClickAPageOrAndEnterEscClose = transform( "点击页面，或按 ←→ 和 Enter · Esc 关闭" );
        NewBoard = transform( "新建画板" );
        CloseBoardsAndPagesFirst = transform( "先关闭画板和页面" );
        BoardsAndPages = transform( "画板和页面" );
        TypeToFilter = transform( "输入以筛选" );
        BoardsPanelKeysHint = transform(
            "Enter 打开 · Shift+Enter 保持打开 · Tab 画板 · 方向键选择 · F2 重命名 · Delete 删除 · Menu 更多 · Alt+方向键 移动" );
        NoBoardsOrPagesMatch = transform( "无匹配画板或页面" );
        NoPagesMatch = transform( "无匹配页面" );
        More = transform( "更多" );
    }

    public override string CloseTheBoardPeekFirst { get; }

    public override string AllBoardsAndPages { get; }

    public override string NoPagesYet { get; }

    public override string ClickAPageOrAndEnterEscClose { get; }

    public override string NewBoard { get; }

    public override string CloseBoardsAndPagesFirst { get; }

    public override string BoardsAndPages { get; }

    public override string TypeToFilter { get; }

    public override string BoardsPanelKeysHint { get; }

    public override string NoBoardsOrPagesMatch { get; }

    public override string NoPagesMatch { get; }

    public override string More { get; }
}
