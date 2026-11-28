namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseChromeNoticesText : ChromeNoticesText
{
    private readonly string _everythingIsInThePalette;

    private readonly string _leftPassthrough;

    private readonly string _renderProfile;

    public SimplifiedChineseChromeNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _printExported = transform( "打印颜色：绘图显示为白纸上的效果，并按此效果导出" );
        _printCanvas = transform( "打印颜色：绘图显示为白纸上的效果" );
        _contrastExported = transform( "高对比度颜色：笔迹在画板上更醒目，并按此效果导出" );
        _contrastCanvas = transform( "高对比度颜色：笔迹在画板上更醒目" );
        _on = transform( "已开启 {0}" );
        _toLeave = transform( "{0} · 按 {1} 退出" );
        _spotlight = transform( "聚光灯 {0:0.##}×" );
        _highlightRingSize = transform( "高亮圆环大小：{0:0.##} 像素" );
        _saving = transform( "正在保存 {0}{1}" );
        _inputHudPlace = transform( "输入提示位置：{0}" );
        _leftPassthrough = transform( "{0} · 穿透已关闭" );
        _renderProfile = transform( "渲染配置：{0}" );
        PresentationMode = transform( "演示模式" );
        InputHUDOn = transform( "输入提示已开启" );
        InputHUDOff = transform( "输入提示已关闭" );
        HaloOnEveryStrokeAndShape = transform( "笔迹光晕：用于每个笔画和形状" );
        HaloWhereInkIsHardToSee = transform( "笔迹光晕：用于难以看清的笔迹" );
        HaloAroundInkOff = transform( "笔迹光晕已关闭" );
        SmartGuidesOn = transform( "智能参考线已开启" );
        SmartGuidesOff = transform( "智能参考线已关闭" );
        FloatingBoardPageBadgeOn = transform( "悬浮画板/页面标记已开启" );
        FloatingBoardPageBadgeOff = transform( "悬浮画板/页面标记已关闭" );
        ZoomPillOn = transform( "缩放标签片已开启" );
        ZoomPillOff = transform( "缩放标签片已关闭" );
        EnterANameEnterSavesEscapeCancels = transform( "输入名称；按 Enter 保存，按 Escape 取消。" );
        StyleLibraryPersistenceIsNotAvailableYet = transform( "暂时无法保存样式库。" );
        PresenterModeOff = transform( "演示模式已关闭" );
        PresenterMode = transform( "演示模式" );
        FocusModeOff = transform( "专注模式已关闭" );
        _everythingIsInThePalette = transform( "工具栏已隐藏。所有命令仍在命令面板中：{0}" );
        ToolbarAndStatusBarShown = transform( "工具栏和状态栏已显示" );
        FocusMode = transform( "专注模式" );
        PassingThroughOneStrokeDrawn = transform( "正在穿透 · 已绘制一笔" );
        PassthroughOff = transform( "穿透已关闭" );
        Passthrough = transform( "穿透" );
        PassthroughLeaveHint = transform( "穿透 · 使用穿透绑定或 wayscriber --passthrough 退出" );
        PassthroughInputReachesTheDesktopUntilDraw = transform( "穿透 · 输入将传至桌面，点击“绘制”后可绘图" );
        DrawingPassThroughOrEscapeToStop = transform( "正在绘制 · 选择“穿透”或按 Escape 停止" );
        DrawingOneStrokeEscapeToStop = transform( "正在绘制一笔 · 按 Escape 停止" );
        PassingThroughDrawToDrawAgain = transform( "正在穿透 · 点击“绘制”再次绘图" );
        PassthroughNeedsALayerShellCompositor = transform( "穿透需要支持 layer-shell 的合成器" );
        PassthroughNeedsRoomForItsDrawChip = transform( "穿透需要足够空间显示“绘制”标签片" );
        PassthroughNeedsTheLiveDesktop = transform( "穿透需要实时桌面" );
        PassthroughNeedsTheLiveDesktopGoLiveFirst = transform( "穿透需要实时桌面 · 请先恢复实时画面" );
        PassthroughWaitsForWhatIsUnderWayToFinish = transform( "穿透正在等待当前操作完成" );
        ColourProfileSelectedCanvasPreviewOff = transform( "已选择颜色配置（画布预览已关闭）" );
        NormalColours = transform( "常规颜色" );
        ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved = transform( "工具默认值已重置为配置默认值；绘图已保留" );
        FreezeTheScreenToPreviewSpotlightMagnification = transform( "请冻结屏幕以预览聚光灯放大倍数。" );
    }

    public override string LeftPassthrough( string notice ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _leftPassthrough, notice );

    public override string RenderProfile( string name ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _renderProfile, name );

    public override string PresentationMode { get; }

    public override string InputHUDOn { get; }

    public override string InputHUDOff { get; }

    public override string HaloOnEveryStrokeAndShape { get; }

    public override string HaloWhereInkIsHardToSee { get; }

    public override string HaloAroundInkOff { get; }

    public override string SmartGuidesOn { get; }

    public override string SmartGuidesOff { get; }

    public override string FloatingBoardPageBadgeOn { get; }

    public override string FloatingBoardPageBadgeOff { get; }

    public override string ZoomPillOn { get; }

    public override string ZoomPillOff { get; }

    public override string EnterANameEnterSavesEscapeCancels { get; }

    public override string StyleLibraryPersistenceIsNotAvailableYet { get; }

    public override string PresenterModeOff { get; }

    public override string PresenterMode { get; }

    public override string FocusModeOff { get; }

    public override string EverythingIsInThePalette( string key ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _everythingIsInThePalette, key );

    public override string ToolbarAndStatusBarShown { get; }

    public override string FocusMode { get; }

    public override string PassingThroughOneStrokeDrawn { get; }

    public override string PassthroughOff { get; }

    public override string Passthrough { get; }

    public override string PassthroughLeaveHint { get; }

    public override string PassthroughInputReachesTheDesktopUntilDraw { get; }

    public override string DrawingPassThroughOrEscapeToStop { get; }

    public override string DrawingOneStrokeEscapeToStop { get; }

    public override string PassingThroughDrawToDrawAgain { get; }

    public override string PassthroughNeedsALayerShellCompositor { get; }

    public override string PassthroughNeedsRoomForItsDrawChip { get; }

    public override string PassthroughNeedsTheLiveDesktop { get; }

    public override string PassthroughNeedsTheLiveDesktopGoLiveFirst { get; }

    public override string PassthroughWaitsForWhatIsUnderWayToFinish { get; }

    public override string ColourProfileSelectedCanvasPreviewOff { get; }

    public override string NormalColours { get; }

    public override string ToolDefaultsResetToConfigurationDefaultsDrawingsWerePreserved { get; }

    public override string FreezeTheScreenToPreviewSpotlightMagnification { get; }
}
