namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCanvasText : CanvasText
{
    public SimplifiedChineseCanvasText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Circle = transform( "圆" );
        Ellipse = transform( "椭圆" );
        Line = transform( "直线" );
        Rectangle = transform( "矩形" );
        Triangle = transform( "三角形" );
        _recognizedWithKey = transform( "{0} · {1} 保留笔迹" );
        _recognizedUndo = transform( "{0} · 撤销保留笔迹" );
        CropHint = transform( "裁剪 · Enter 应用 · Escape 取消" );
        InvalidPolygon = transform( "多边形至少需要 3 个不共线的不同点。" );
        DesktopCaptureDisabledUseSecure = transform( "桌面截图已禁用；请使用安全遮盖、涂黑或画板背景" );
        FinishCroppingWithEnterOrCancelWithEscape = transform( "按 Enter 完成裁剪，或按 Escape 取消" );
        EditNotCommittedPageUnchanged = transform( "无法提交编辑；已保存页面未更改。" );
        Callout = transform( "步骤标记" );
        WindowTooSmallForTheMenu = transform( "窗口过小，无法显示菜单" );
        ContextMenuOff = transform( "右键菜单已在设置中关闭" );
        PolygonHint = transform( "点击添加点 · Enter 或双击完成 · Backspace 移除 · Esc 取消" );
    }


    public override string DesktopCaptureDisabledUseSecure { get; }

    public override string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public override string EditNotCommittedPageUnchanged { get; }

    public override string Callout { get; }

    public override string WindowTooSmallForTheMenu { get; }

    public override string ContextMenuOff { get; }

    public override string PolygonHint { get; }
}
