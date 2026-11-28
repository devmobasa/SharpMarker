namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseRefusalsText : RefusalsText
{
    private readonly string _pageLimit;

    private readonly string _boardLimit;

    private readonly string _noBoard;

    public SimplifiedChineseRefusalsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Reasons = BuildReasons( transform );
        _pageLimit = transform( "已达到 {0} 页的页面上限" );
        _boardLimit = transform( "已达到 {0} 个画板的上限" );
        _noBoard = transform( "没有编号为 {0} 的画板" );
        CloseReviewFirst = transform( "请先关闭预览" );
        FinishTypingFirst = transform( "请先完成输入" );
        FinishOrCancelTheCrop = transform( "请完成或取消裁剪" );
        FinishThePointerInteractionBeforeChangingTheEraser = transform( "请先结束指针交互，再更改橡皮擦" );
        EnableTheToolbarInTheConfiguratorFirst = transform( "请先在配置器中启用工具栏" );
        SessionSavingIsDisabled = transform( "会话保存已禁用" );
        CaptureIsDisabledInConfig = transform( "配置中已禁用截图。" );
        PDFExportIsDisabledInConfig = transform( "配置中已禁用 PDF 导出。" );
        SVGExportIsDisabledInConfig = transform( "配置中已禁用 SVG 导出。" );
        PNGExportIsDisabledInConfig = transform( "配置中已禁用 PNG 导出。" );
        QuickHelpNeedsVisibleChrome = transform( "请退出演示、专注或穿透模式以查看快速帮助" );
        TourNeedsVisibleChrome = transform( "请退出演示、专注或穿透模式以查看导览" );
        PresenterModeKeepsTheLaser = transform( "演示模式锁定激光；请退出演示模式后再选择其他工具" );
        OnlyWhileZoomed = transform( "仅在缩放时可用" );
        TheBoardIsWhereItStarted = transform( "画板已在初始位置" );
        AlreadyAtTheLargestZoom = transform( "已达到最大缩放倍数" );
        OnlyOnTheLiveDesktop = transform( "仅在实时桌面上可用" );
        FinishComposingTextFirst = transform( "请先完成文本组字" );
        FinishCroppingWithEnterOrCancelWithEscape = transform( "按 Enter 完成裁剪，或按 Escape 取消" );
        FinishThePolygonFirst = transform( "请先完成多边形" );
        FinishThePointerInteractionFirst = transform( "先完成指针操作" );
        FinishTheCurrentOperationFirst = transform( "请先完成当前操作" );
        SelectObjectsToCopy = transform( "请选择要复制的对象" );
        TheSelectionIsLocked = transform( "选区已锁定" );
        SelectOneImage = transform( "请选择一张图像" );
        TheImageIsLocked = transform( "图像已锁定" );
        NothingToUndoDeletePageForImage = transform( "没有可撤销的操作。删除页面可移除其图像。" );
        NothingToUndo = transform( "没有可撤销的操作" );
        NothingToRedo = transform( "没有可重做的操作" );
        NothingToReplay = transform( "没有可回放的内容" );
        RecordingBusy = transform( "录制正在开始或保存" );
        StopTheRecordingFirst = transform( "请先停止录制" );
        NoUnfinishedRecording = transform( "没有未完成的录制" );
        NoReplayMarks = transform( "没有可清除的回放标记" );
        ChooseTheSelectToolFirst = transform( "请先选择“选择”工具" );
        SelectAnObjectFirst = transform( "请先选择一个对象" );
        TheSelectionIsAlreadyGrouped = transform( "选区已组合" );
        SelectAtLeastTwoObjects = transform( "请至少选择两个对象" );
        SelectAtLeastThreeObjects = transform( "请至少选择三个对象" );
        SelectAGroupFirst = transform( "请先选择一个组合" );
        SelectOneTextObject = transform( "请选择一个文本对象" );
        ThereIsNoRepeatableObjectActionForThisSelection = transform( "此选区没有可重复的对象操作。" );
        ChooseAStylePresetFirst = transform( "请先选择样式预设" );
        LiveDesktopBoardCannotBeDuplicated = transform( "不能为实时桌面的画板创建副本" );
        TheLiveDesktopSBoardStays = transform( "实时桌面的画板必须保留" );
        NoDeletedBoard = transform( "没有已删除的画板" );
        ThisPageShowsItsBoardAlready = transform( "此页面已显示其所属画板" );
        AlreadyTheFirstPinnedBoard = transform( "已是第一个固定画板" );
        AlreadyTheFirstBoard = transform( "已是第一个画板" );
        AlreadyTheLastPinnedBoard = transform( "已是最后一个固定画板" );
        AlreadyTheLastBoard = transform( "已是最后一个画板" );
        NoOtherBoard = transform( "没有其他画板" );
        APictureStaysOffTheLiveDesktop = transform( "不能将图片放到实时桌面上" );
        AlreadyAtTheFirstPage = transform( "已是第一页" );
        AlreadyAtTheLastPage = transform( "已是最后一页" );
        NoDeletedPage = transform( "没有已删除的页面" );
        NoPageToGoBackTo = transform( "没有可返回的页面" );
        NothingOnThisPageToExport = transform( "此页面没有可导出的内容" );
        NothingOnThisBoardToExport = transform( "此画板没有可导出的内容" );
        NothingOnAnyPageToExport = transform( "所有页面均无可导出的内容" );
        FinishTheCurrentOperationBeforeImportingAnImage = transform( "请先完成当前操作，再导入图像。" );
        FinishTheCurrentGestureFirst = transform( "请先完成当前手势" );
        MovingBetweenMonitorsIsDisabledInSettings = transform( "设置中已禁用跨显示器移动" );
        CloseReviewBeforeMovingToAnotherMonitor = transform( "请先关闭预览，再移至其他显示器" );
        GoLiveAndResetZoomBeforeMovingMonitor = transform( "请先恢复实时画面并重置缩放，再移至其他显示器" );
        FinishTheCurrentOperationBeforeMovingToAnotherMonitor = transform( "请先完成当前操作，再移至其他显示器" );
        NoOtherMonitorIsConnected = transform( "未连接其他显示器" );
        MovingBetweenMonitorsNeedsALayerShellOrFullscreen = transform( "跨显示器移动需要 layer-shell 或全屏叠层" );
    }

    public override string PageLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _pageLimit, maximum );

    public override string BoardLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _boardLimit, maximum );

    public override string NoBoard( int number ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _noBoard, number );

    public override string CloseReviewFirst { get; }

    public override string FinishTypingFirst { get; }

    public override string FinishOrCancelTheCrop { get; }

    public override string FinishThePointerInteractionBeforeChangingTheEraser { get; }

    public override string EnableTheToolbarInTheConfiguratorFirst { get; }

    public override string SessionSavingIsDisabled { get; }

    public override string CaptureIsDisabledInConfig { get; }

    public override string PDFExportIsDisabledInConfig { get; }

    public override string SVGExportIsDisabledInConfig { get; }

    public override string PNGExportIsDisabledInConfig { get; }

    public override string QuickHelpNeedsVisibleChrome { get; }

    public override string TourNeedsVisibleChrome { get; }

    public override string PresenterModeKeepsTheLaser { get; }

    public override string OnlyWhileZoomed { get; }

    public override string TheBoardIsWhereItStarted { get; }

    public override string AlreadyAtTheLargestZoom { get; }

    public override string OnlyOnTheLiveDesktop { get; }

    public override string FinishComposingTextFirst { get; }

    public override string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public override string FinishThePolygonFirst { get; }

    public override string FinishThePointerInteractionFirst { get; }

    public override string FinishTheCurrentOperationFirst { get; }

    public override string SelectObjectsToCopy { get; }

    public override string TheSelectionIsLocked { get; }

    public override string SelectOneImage { get; }

    public override string TheImageIsLocked { get; }

    public override string NothingToUndoDeletePageForImage { get; }

    public override string NothingToUndo { get; }

    public override string NothingToRedo { get; }

    public override string NothingToReplay { get; }

    public override string RecordingBusy { get; }

    public override string StopTheRecordingFirst { get; }

    public override string NoUnfinishedRecording { get; }

    public override string NoReplayMarks { get; }

    public override string ChooseTheSelectToolFirst { get; }

    public override string SelectAnObjectFirst { get; }

    public override string TheSelectionIsAlreadyGrouped { get; }

    public override string SelectAtLeastTwoObjects { get; }

    public override string SelectAtLeastThreeObjects { get; }

    public override string SelectAGroupFirst { get; }

    public override string SelectOneTextObject { get; }

    public override string ThereIsNoRepeatableObjectActionForThisSelection { get; }

    public override string ChooseAStylePresetFirst { get; }

    public override string LiveDesktopBoardCannotBeDuplicated { get; }

    public override string TheLiveDesktopSBoardStays { get; }

    public override string NoDeletedBoard { get; }

    public override string ThisPageShowsItsBoardAlready { get; }

    public override string AlreadyTheFirstPinnedBoard { get; }

    public override string AlreadyTheFirstBoard { get; }

    public override string AlreadyTheLastPinnedBoard { get; }

    public override string AlreadyTheLastBoard { get; }

    public override string NoOtherBoard { get; }

    public override string APictureStaysOffTheLiveDesktop { get; }

    public override string AlreadyAtTheFirstPage { get; }

    public override string AlreadyAtTheLastPage { get; }

    public override string NoDeletedPage { get; }

    public override string NoPageToGoBackTo { get; }

    public override string NothingOnThisPageToExport { get; }

    public override string NothingOnThisBoardToExport { get; }

    public override string NothingOnAnyPageToExport { get; }

    public override string FinishTheCurrentOperationBeforeImportingAnImage { get; }

    public override string FinishTheCurrentGestureFirst { get; }

    public override string MovingBetweenMonitorsIsDisabledInSettings { get; }

    public override string CloseReviewBeforeMovingToAnotherMonitor { get; }

    public override string GoLiveAndResetZoomBeforeMovingMonitor { get; }

    public override string FinishTheCurrentOperationBeforeMovingToAnotherMonitor { get; }

    public override string NoOtherMonitorIsConnected { get; }

    public override string MovingBetweenMonitorsNeedsALayerShellOrFullscreen { get; }
}
