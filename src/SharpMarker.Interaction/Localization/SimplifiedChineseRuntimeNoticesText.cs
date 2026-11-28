namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseRuntimeNoticesText : RuntimeNoticesText
{
    public SimplifiedChineseRuntimeNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _pastedOne = transform( "已粘贴 {0} 个对象" );
        _pastedMany = transform( "已粘贴 {0} 个对象" );
        _copiedOne = transform( "已复制 {0} 个字符{1}" );
        _copiedMany = transform( "已复制 {0} 个字符{1}" );
        _unreadable = transform( " · 部分文字无法识别" );
        _removedKeys = transform( "（已移除 {0}）" );
        _previousKeys = transform( "（原为 {0}）" );
        NoShortcut = transform( "无快捷键" );
        _undoProgress = transform( "正在撤销 {0}/{1} · 按任意键停止" );
        _redoProgress = transform( "正在重做 {0}/{1} · 按任意键停止" );
        MeasureOutputChanged = transform( "测量已关闭：输出已更改" );
        OperationFailed = transform( "操作失败；绘图已保留" );
        BackgroundDecodeFailed = transform( "无法解码图像背景" );
        ScreenFrozen = transform( "屏幕已冻结" );
        MonitorFrozen = transform( "此显示器已冻结 · 其他显示器保持实时" );
        TextCopied = transform( "文字已复制" );
        _picked = transform( "已选取 {0}" );
        _skippedLockedObjectS = transform( "已跳过 {0} 个锁定的对象。" );
        _paletteSize = transform( "面板大小 {0}%" );
        _toolbarSize = transform( "工具栏大小 {0}%" );
        _pageLimitOfReached = transform( "已达到 {0} 页的页面上限" );
        _shapesPerPageLimitReached = transform( "已达到每页 {0} 个图形的上限；请删除绘图或在设置中提高“每页最多图形数”。" );
        _boardLimitOfReached = transform( "已达到 {0} 个画板的上限" );
        _imported = transform( "已导入 {0}" );
        _importedPdf = transform( "{0}：已导入 {1} 页" );
        _importedPdfPartly = transform( "{0}：已导入 {1} 页，{2} 页未导入" );
        _isAlreadyItsShortcut = transform( "{0} 已是其快捷键" );
        _alreadyRuns = transform( "{0} 已用于执行 {1}" );
        _hasNoShortcutNow = transform( "{0} 现已无快捷键" );
        _nowRunsOn = transform( "{0} 现由 {1} 触发" );
        _hasNoShortcut = transform( "{0} 无快捷键" );
        _shortcutClearedWithPrevious = transform( "{0} 现已无快捷键{1}" );
        _notResetCannotBeItsShortcut = transform( "未重置：{0} 不能作为其快捷键" );
        _notResetConfigurationAlsoGives = transform( "未重置：配置也将 {0} 分配给了 {1}" );
        _notResetRunsNow = transform( "未重置：{0} 目前用于执行 {1}" );
        _alreadyHasItsDefaultShortcut = transform( "{0} 已使用默认快捷键" );
        _isBackTo = transform( "{0} 已恢复为 {1}{2}" );
        _runsNow = transform( "；{0} 目前用于执行 {1}" );
        _notChangedWouldBeRemovedFrom = transform( "未更改：这会从 {1} 移除 {0}" );
        _notChangedWouldBeAddedTo = transform( "未更改：这会将 {0} 添加到 {1}" );
        ChooseAnImage = transform( "选择图像…" );
        Cut = transform( "剪切" );
        ShapesCopied = transform( "形状已复制" );
        CopiedInsideOnly = transform( "仅在 Wayscriber 内复制；系统剪贴板不可用" );
        TheClipboardCouldNotBeUsed = transform( "无法使用剪贴板" );
        PasteCanceledBecauseThePageChanged = transform( "页面已更改，粘贴已取消" );
        DesktopCaptureDisabledUseBlackOut = transform( "桌面截图已禁用；请使用涂黑或画板背景" );
        DesktopFreezeTimedOutTryAgain = transform( "桌面冻结超时；请重试" );
        AddingImage = transform( "正在添加图像…" );
        ImageInsertionCanceledOrTimedOut = transform( "图像插入已取消或超时" );
        RegionCaptureNeedsExactCapture = transform( "截取区域需要此输出的精确截图" );
        FreezeScreenRequiresAVerifiedCaptureOfThisOutput = transform( "冻结屏幕需要此输出经过验证的截图；屏幕保持实时画面" );
        ScreenColorPickingIsUnavailable = transform( "无法从屏幕取色" );
        ClipboardHoldsNoColour = transform( "剪贴板中没有颜色；请复制类似 #3584E4 的颜色值" );
        TheSelectionIsLocked = transform( "选区已锁定" );
        SelectAnObjectFirst = transform( "请先选择一个对象" );
        SelectAtLeastTwoObjects = transform( "请至少选择两个对象" );
        TheSelectionIsAlreadyGrouped = transform( "选区已组合" );
        NoDrawingsToClear = transform( "没有可清除的绘图" );
        ImageLimitReached = transform( "已达到图像数量上限" );
        ImageStorageBudgetFull = transform( "图像存储空间已满；请删除不需要的页面或新建会话" );
        NoDrawingsToClearThePageImageStays = transform( "没有可清除的绘图；页面图像已保留" );
        NothingToUndo = transform( "没有可撤销的操作" );
        TheLastPageCannotBeDeleted = transform( "不能删除最后一个页面" );
        NoDeletedPage = transform( "没有已删除的页面" );
        NoChange = transform( "无更改" );
        SelectionCannotChangeInCurrentState = transform( "当前状态下无法更改选中的对象。" );
        ImageReloaded = transform( "图像已重新加载" );
        PageImageReloaded = transform( "页面图像已重新加载" );
        SelectOneImageToCrop = transform( "请选择一张要裁剪的图像" );
        TheImageIsLocked = transform( "图像已锁定" );
        ImageUnavailableRetryOrRemoveIt = transform( "图像不可用；请重试或移除" );
        ResetCrop = transform( "重置裁剪" );
        Crop = transform( "裁剪" );
        ChangeExceedsEditingLimits = transform( "更改超出文档的编辑限制" );
        ColorCopied = transform( "颜色已复制" );
        NothingToReplayTheStepsOnlyChangedTheBackground = transform( "没有可回放的内容：这些步骤只更改了背景" );
        UnfinishedRecordingFound = transform( "发现未完成的录制：请使用“恢复录制”或“丢弃录制”" );
        ReplayStartMarked = transform( "已标记回放起点" );
        ReplayEndMarked = transform( "已标记回放终点" );
        ReplayMarksCleared = transform( "已清除回放标记" );
        ACutNeedsTwoSteps = transform( "剪切范围至少需要两步" );
        PlaybackStopped = transform( "播放已停止" );
        UndoAllFinished = transform( "全部撤销已完成" );
        RedoAllFinished = transform( "全部重做已完成" );
        StepUndoFinished = transform( "分步撤销已完成" );
        StepRedoFinished = transform( "分步重做已完成" );
        Redaction = transform( "遮盖" );
        DesktopCaptureDisabledUseSecure = transform( "桌面截图已禁用；请使用安全遮盖、涂黑或画板背景" );
        RedactionQueuedWhileTheDesktopFreezes = transform( "正在冻结桌面，遮盖已排队…" );
        FreezingDesktopForRedaction = transform( "正在为遮盖冻结桌面…" );
        RedactionAddedAsSecure = transform( "已添加安全遮盖" );
        RedactionCanceledBecauseItsTargetChanged = transform( "目标已更改，遮盖已取消" );
        DesktopFrozenForBlur = transform( "已为模糊冻结桌面 · 恢复实时画面或 Ctrl+Shift+T 可返回实时屏幕" );
        DesktopFreezeFailedRedactionAddedAsSecure = transform( "桌面冻结失败；已添加安全遮盖" );
        RegionReviewNeedsDirectCaptureOfThisOutput = transform( "区域预览需要此输出的直接截图" );
        Measure = transform( "测量" );
        ScreenCaptureForTextRecognitionFailed = transform( "用于文字识别的屏幕截图失败" );
        ExactCaptureFailed = transform( "无法精确截取屏幕" );
        TheOpenedSessionWasInvalid = transform( "打开的会话无效" );
        EscapeClosesPanelsAndCannotBeAShortcut = transform( "Escape 用于关闭面板，不能作为快捷键" );
        ThatKeyCannotBeAShortcut = transform( "该按键不能作为快捷键" );
        NoTextFound = transform( "未找到文字" );
        TextRecognitionTimedOut = transform( "文字识别超时" );
    }

    public override string OperationFailed { get; }

    public override string BackgroundDecodeFailed { get; }

    public override string ScreenFrozen { get; }

    public override string MonitorFrozen { get; }

    public override string TextCopied { get; }

    public override string ChooseAnImage { get; }

    public override string Cut { get; }

    public override string ShapesCopied { get; }

    public override string CopiedInsideOnly { get; }

    public override string TheClipboardCouldNotBeUsed { get; }

    public override string PasteCanceledBecauseThePageChanged { get; }

    public override string DesktopCaptureDisabledUseBlackOut { get; }

    public override string DesktopFreezeTimedOutTryAgain { get; }

    public override string AddingImage { get; }

    public override string ImageInsertionCanceledOrTimedOut { get; }

    public override string RegionCaptureNeedsExactCapture { get; }

    public override string FreezeScreenRequiresAVerifiedCaptureOfThisOutput { get; }

    public override string ScreenColorPickingIsUnavailable { get; }

    public override string ClipboardHoldsNoColour { get; }

    public override string TheSelectionIsLocked { get; }

    public override string SelectAnObjectFirst { get; }

    public override string SelectAtLeastTwoObjects { get; }

    public override string TheSelectionIsAlreadyGrouped { get; }

    public override string NoDrawingsToClear { get; }

    public override string ImageLimitReached { get; }

    public override string ImageStorageBudgetFull { get; }

    public override string NoDrawingsToClearThePageImageStays { get; }

    public override string NothingToUndo { get; }

    public override string TheLastPageCannotBeDeleted { get; }

    public override string NoDeletedPage { get; }

    public override string NoChange { get; }

    public override string SelectionCannotChangeInCurrentState { get; }

    public override string ImageReloaded { get; }

    public override string PageImageReloaded { get; }

    public override string SelectOneImageToCrop { get; }

    public override string TheImageIsLocked { get; }

    public override string ImageUnavailableRetryOrRemoveIt { get; }

    public override string ResetCrop { get; }

    public override string Crop { get; }

    public override string ChangeExceedsEditingLimits { get; }

    public override string ColorCopied { get; }

    public override string NothingToReplayTheStepsOnlyChangedTheBackground { get; }

    public override string UnfinishedRecordingFound { get; }

    public override string ReplayStartMarked { get; }

    public override string ReplayEndMarked { get; }

    public override string ReplayMarksCleared { get; }

    public override string ACutNeedsTwoSteps { get; }

    public override string PlaybackStopped { get; }

    public override string UndoAllFinished { get; }

    public override string RedoAllFinished { get; }

    public override string StepUndoFinished { get; }

    public override string StepRedoFinished { get; }

    public override string Redaction { get; }

    public override string DesktopCaptureDisabledUseSecure { get; }

    public override string RedactionQueuedWhileTheDesktopFreezes { get; }

    public override string FreezingDesktopForRedaction { get; }

    public override string RedactionAddedAsSecure { get; }

    public override string RedactionCanceledBecauseItsTargetChanged { get; }

    public override string DesktopFrozenForBlur { get; }

    public override string DesktopFreezeFailedRedactionAddedAsSecure { get; }

    public override string RegionReviewNeedsDirectCaptureOfThisOutput { get; }

    public override string Measure { get; }

    public override string ScreenCaptureForTextRecognitionFailed { get; }

    public override string ExactCaptureFailed { get; }

    public override string TheOpenedSessionWasInvalid { get; }

    public override string EscapeClosesPanelsAndCannotBeAShortcut { get; }

    public override string ThatKeyCannotBeAShortcut { get; }

    public override string NoTextFound { get; }

    public override string TextRecognitionTimedOut { get; }
}
