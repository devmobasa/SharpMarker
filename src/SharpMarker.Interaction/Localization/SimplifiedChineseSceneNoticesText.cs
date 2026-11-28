namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSceneNoticesText : SceneNoticesText
{
    public SimplifiedChineseSceneNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _unpin = transform( "已取消固定 {0}" );
        _pin = transform( "已固定 {0}" );
        _noBoard = transform( "没有编号为 {0} 的画板" );
        _boardDeleted = transform( "已删除画板：{0}" );
        _restored = transform( "已恢复 {0}" );
        _boardDuplicated = transform( "已创建画板副本：{0}" );
        _pageDeleted = transform( "已删除页面：{0}" );
        _movedTo = transform( "已将 {0} 移至 {1}" );
        _copiedTo = transform( "已将 {0} 复制到 {1}" );
        _noBoardShowingTheLiveDesktop = transform( "没有编号为 {0} 的画板；正在显示实时桌面" );
        CanvasPositionReset = transform( "画布位置已重置" );
        NoRecentBoard = transform( "没有最近使用的画板" );
        NoOtherBoardOpens = transform( "没有其他可打开的画板" );
        ThatChangeCouldNotBeMade = transform( "无法进行此更改" );
        NameThePageEnterSavesEscapeCancels = transform( "为页面命名；按 Enter 保存，按 Escape 取消。" );
        EnterANameEnterSavesEscapeCancels = transform( "输入名称；按 Enter 保存，按 Escape 取消。" );
        SceneChanged = transform( "页面已更改" );
        NameTheBoardEnterSavesEscapeCancels = transform( "为画板命名；按 Enter 保存，按 Escape 取消。" );
        GoLive = transform( "恢复实时画面" );
        BackToLiveScreenBlursWait = transform( "已返回实时屏幕 · 模糊效果等待下次冻结" );
        BackToTheLiveScreen = transform( "已返回实时屏幕" );
    }

    public override string CanvasPositionReset { get; }

    public override string NoRecentBoard { get; }

    public override string NoOtherBoardOpens { get; }

    public override string ThatChangeCouldNotBeMade { get; }

    public override string NameThePageEnterSavesEscapeCancels { get; }

    public override string EnterANameEnterSavesEscapeCancels { get; }

    public override string SceneChanged { get; }

    public override string NameTheBoardEnterSavesEscapeCancels { get; }

    public override string GoLive { get; }

    public override string BackToLiveScreenBlursWait { get; }

    public override string BackToTheLiveScreen { get; }
}
