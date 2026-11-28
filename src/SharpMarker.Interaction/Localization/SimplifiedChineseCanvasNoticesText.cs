namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCanvasNoticesText : CanvasNoticesText
{
    public SimplifiedChineseCanvasNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _clearedOne = transform( "已清空 {0} 项绘图{1}" );
        _clearedMany = transform( "已清空 {0} 项绘图{1}" );
        _undoSuffix = transform( " · 按 {0} 撤销" );
        _stoppedImages = transform( "已停止：下一步恢复的图像将超出会话上限；请先删除不需要的页面" );
        _undoImages = transform( "撤销恢复的图像将超出会话上限；请先删除不需要的页面" );
        _redoImages = transform( "重做恢复的图像将超出会话上限；请先删除不需要的页面" );
        PickARegionOnTheLiveDesktop = transform( "请在实时桌面上选择区域" );
        RegionNeedsDirectCapture = transform( "将区域截为图像需要此输出的直接截图" );
        AllDrawingsAreLockedOrInALockedGroup = transform( "所有绘图均已锁定或位于锁定的组合中" );
        SelectOneTextObject = transform( "请选择一个文本对象" );
        TheLastObjectActionCannotBeRepeated = transform( "无法重复上次对象操作。" );
        Rotate = transform( "旋转" );
        ThisCommandIsNotAvailableInTheOverlay = transform( "此命令无法在叠层中使用" );
        TextKeptWaitAMomentBeforeClosing = transform( "文本已保留 · 请稍后再关闭" );
        Exit = transform( "退出" );
        Requested = transform( "已请求" );
    }

    public override string PickARegionOnTheLiveDesktop { get; }

    public override string RegionNeedsDirectCapture { get; }


    public override string AllDrawingsAreLockedOrInALockedGroup { get; }

    public override string SelectOneTextObject { get; }

    public override string TheLastObjectActionCannotBeRepeated { get; }

    public override string Rotate { get; }

    public override string ThisCommandIsNotAvailableInTheOverlay { get; }

    public override string TextKeptWaitAMomentBeforeClosing { get; }

    public override string Exit { get; }

    public override string Requested { get; }
}
