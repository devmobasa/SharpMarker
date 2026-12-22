namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCaptureText : CaptureText
{
    public override System.Collections.Immutable.ImmutableArray<string> ExportButtons { get; }

    public override System.Collections.Immutable.ImmutableArray<string> RegionButtons { get; }

    public SimplifiedChineseCaptureText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        AddMarkNote = transform( "添加备注…" );
        MakeMarkFirst = transform( "设为 1 号" );
        MarkNumber = transform( "编号" );
        MarkNumberNeedsSelection = transform( "请先在屏幕标注画布上选择一个标记。" );
        RemoveMarkNumber = transform( "移除编号" );
        NumberThisMark = transform( "为此标记编号" );
        MarkNeedsNumber = transform( "请选择“为此标记编号”来恢复编号。" );
        MarkAlreadyNumbered = transform( "此标记已有编号。" );
        UnnumberedMarksHeading = transform( "未编号" );
        MarkNoteAction = transform( "编辑标记备注" );
        MarkNotePlaceholder = transform( "标记备注" );
        MarkNoteHint = transform( "按 Enter 保存备注 · 按 Esc 取消 · 清空可删除备注" );
        MarkNoteNeedsMark = transform( "请先在屏幕标注画布上绘制或选择一个标记。" );
        _markNoteLength = transform( "标记备注限 {0} 个字符。" );
        PortalPurpose = transform( "桌面将询问是否共享屏幕，让 Wayscriber 在此设备上截图或使用绘图工具。" );
        PortalColorPurpose = transform( "桌面会请你选取一种颜色，供 Wayscriber 的绘图工具使用。" );
        PortalRecordingPurpose = transform( "桌面会请你共享一个屏幕，供 Wayscriber 录制。" );
        TextLegend = transform( "拖选文字以复制 · 点击窗口 · Ctrl+A 全屏 · Esc 取消" );
        ImageLegend = transform( "拖选区域或点击窗口以添加图像 · Esc 取消" );
        RegionLegend = transform( "拖选区域或点击窗口 · Ctrl+A 全屏 · Esc 取消" );
        RegionWindowsLegend = transform( "拖选区域或点击窗口 · Ctrl+A 全屏 · Space 选择窗口 · Esc 取消" );
        TextWindowsLegend = transform( "拖选文字或点击窗口 · Ctrl+A 全屏 · Space 选择窗口 · Esc 取消" );
        ImageWindowsLegend = transform( "拖选区域或点击窗口以添加图像 · Space 选择窗口 · Esc 取消" );
        WindowLegend = transform( "点击窗口 · Super+方向键选择 · Enter 选取 · Space 返回区域 · Esc 取消" );
        DrawingsUnavailable = transform( "绘图不可用；仍可使用原始截图" );
        ImageNotAdded = transform( "未添加图像；重试添加到画板或选择其他目标" );
        RegionHint = transform( "Ctrl+C 复制 · Ctrl+S 保存 · Enter 两者 · B 添加到画板 · X 裁切 · D 绘图 · Ctrl+arrows 修边 · Esc 取消" );
        _cutPreviewFailed = transform( "裁切预览失败；撤销或重置以恢复。{0}" );
        _pxOf = transform( "{0} × {1} 像素，原尺寸 {2} × {3} · {4}" );
        CloseTheRegionPickerFirst = transform( "先关闭区域选择器" );
        FreezingTheScreen = transform( "正在冻结屏幕…" );
        EnterCtrlCCopyCtrlSSaveRReset = transform( "Enter/Ctrl+C：复制 · Ctrl+S：保存 · R：重置 · Esc：关闭" );
        CloseReviewFirst = transform( "请先关闭预览" );
        CutPreviewTimedOut = transform( "裁切预览超时；撤销或重置以恢复" );
        TimedOutRetryCopyOrSave = transform( "已超时；重试复制或保存" );
        CancellationRequestedAwaitingDeliveryOutcome = transform( "已请求取消；正在等待交付结果…" );
        DeliveringEscapeRequestsCancellation = transform( "正在交付… Escape 请求取消" );
        UpdatingCutPreview = transform( "正在更新裁切预览…" );
        CutModeHint = transform( "拖动裁切行或列 · Ctrl+Z 撤销 · Ctrl+Y 重做 · Esc 退出裁切" );
        XCutCtrlZUndoCtrlYRedoR = transform( "X 裁切 · Ctrl+Z 撤销 · Ctrl+Y 重做 · R 重置 · Esc 取消" );
        ThatCutWouldRemoveTheEntireRemainingImage = transform( "此裁切会移除整张剩余图像。" );
        Reset = transform( "重置图像" );
        RecentScreenshotFormat = transform( "{0} · {1:yyyy/M/d HH:mm:ss}" );
        Copy = transform( "复制" );
        Save = transform( "保存" );
        Close = transform( "关闭" );
        Both = transform( "两者" );
        Board = transform( "画板" );
        Cancel = transform( "取消" );
        Cut = transform( "裁切" );
        Undo = transform( "撤销" );
        Redo = transform( "重做" );
        IncludeDrawings = transform( "包含绘图" );
        AddingImageEscapeRequestsCancellation = transform( "正在添加图像… Escape 请求取消" );
        ExportButtons = [Reset, Copy, Save, Close];
        RegionButtons = [Copy, Save, Both, Board, Cancel, Cut, Undo, Redo, Reset, IncludeDrawings];
    }

    public override string CloseTheRegionPickerFirst { get; }

    public override string FreezingTheScreen { get; }

    public override string EnterCtrlCCopyCtrlSSaveRReset { get; }

    public override string CloseReviewFirst { get; }

    public override string CutPreviewTimedOut { get; }

    public override string TimedOutRetryCopyOrSave { get; }

    public override string CancellationRequestedAwaitingDeliveryOutcome { get; }

    public override string DeliveringEscapeRequestsCancellation { get; }

    public override string UpdatingCutPreview { get; }

    public override string CutModeHint { get; }

    public override string XCutCtrlZUndoCtrlYRedoR { get; }

    public override string ThatCutWouldRemoveTheEntireRemainingImage { get; }

    public override string Reset { get; }

    public override string RecentScreenshots => "最近的截图";

    protected override string RecentScreenshotFormat { get; }

    public override string ShowScreenshotInFolder => "在文件夹中显示";

    public override string RecentScreenshotMissing => "此截图已不存在。";

    public override string RecentScreenshotCopyFailed => "无法复制此截图。";

    public override string Copy { get; }

    public override string Save { get; }

    public override string Close { get; }

    public override string Both { get; }

    public override string Board { get; }

    public override string Cancel { get; }

    public override string Cut { get; }

    public override string Undo { get; }

    public override string Redo { get; }

    public override string IncludeDrawings { get; }

    public override string AddingImageEscapeRequestsCancellation { get; }

    public override string ProblemReportTitle => "报告问题";

    protected override string ProblemReportSavedFormat => "已保存图像、标记、摘要和诊断信息。{0}";

    public override string ProblemReportSaveFailed => "无法保存问题报告";

    public override string ProblemReportDiagnosticMissing => "没有可用信息。";

    public override string ProblemReportReadingGuide => "请先打开图像 image.png，再参照带编号的标记和诊断文件说明发生了什么。";

    public override string HiddenText => "[已遮盖]";

    public override string BundleReadingGuide => "先打开图像 image.png，再按标记编号回答。";

    public override string AddMarkNote { get; }

    public override string MakeMarkFirst { get; }

    public override string MarkNumber { get; }

    public override string MarkNumberNeedsSelection { get; }

    public override string RemoveMarkNumber { get; }

    public override string NumberThisMark { get; }

    public override string MarkNeedsNumber { get; }

    public override string MarkAlreadyNumbered { get; }

    public override string UnnumberedMarksHeading { get; }

    public override string MarkNoteAction { get; }

    public override string MarkNotePlaceholder { get; }

    public override string MarkNoteHint { get; }

    public override string MarkNoteNeedsMark { get; }

    private readonly string _markNoteLength;

    public override string MarkNoteLengthLimit( int maximum ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _markNoteLength, maximum );

    public override string QuestionCaption => "屏幕标注请求";

    public override string QuestionCaptureUnavailable => "无法截取屏幕。";

    public override string QuestionMarkNow => "开始标注";

    public override string QuestionChooseDisplay => "点击“开始标注”以使用此屏幕。";

    public override string QuestionTimeLeft( int seconds ) => $"剩余 {seconds} 秒";

    public override string QuestionFinishFirst => "请先完成屏幕标注。";

    public override string QuestionInstructions => "先完成文字、便签或多边形。按 Enter 提交，按 Esc 取消。";

    public override string QuestionBadgeTooltip => "点击可添加备注、调整顺序和编号";

    protected override string QuestionBadgeAndKeyHint => "点击编号可添加备注或调整顺序。按 {0} 添加备注。";

    protected override string QuestionBadgeOnlyHint => "点击编号可添加备注或调整顺序。";

    protected override string QuestionSelectedMarkKeyHint => "选中标记后，按 {0} 添加备注。";

    protected override string QuestionSelectedMarkPaletteHint => "选中标记后，在命令面板中选择“添加或编辑标记备注…”。";

    public override string QuestionOriginalPixels => "提交会包含所有标记下方的原始像素。";

    public override string QuestionNeedsSpace => "屏幕空间不足，无法显示标注卡片。";

    public override string QuestionRegionLegend => "拖动选择区域 · Ctrl+A 选择整个屏幕 · Esc 取消";

    public override string QuestionSend => "提交";

    public override string QuestionWindowLegend => "单击窗口 · Super+方向键切换 · Enter 确定 · Esc 取消";
}
