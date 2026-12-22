using System.Globalization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText : WorkerNoticesText
{
    private readonly string _recognitionLanguageMissing;

    public SimplifiedChineseWorkerNoticesText( Func<string, string>? transform = null )
        : base( transform, ChineseWorkerCodes.Captions, ChineseWorkerMessages.Captions )
    {
        transform ??= static value => value;
        _aboutClipboardFailed = transform( "关于窗口已关闭，但无法将已复制的文本保留在剪贴板上：{0}" );
        _sessionSaveFailed = transform( "会话保存失败：{0}" );
        _sessionShapesOverLimit = transform( "此页面有 {1} 个形状，超过了 {0} 个的上限。已保留所有绘图和历史记录。删除形状或提高上限后可继续添加。" );
        _sessionStorageWarning = transform( "会话资源已达到 {0} MiB 警告阈值（{2} 中有 {1} MiB）。请检查已保存的会话。" );
        _noOutputNamed = transform( "没有名为 {0} 的输出" );
        _captureBackendFailed = transform( "{0}：{1}" );
        _captureBackendsFailed = transform( "桌面截图失败（{0}）" );
        _updateCurrent = transform( "Wayscriber 已是最新版本（{0}）。" );
        _updateSourceAvailable = transform( "有可用更新：main 位于 {0}，此构建为 {1}。请在 {2} 中运行 install-local.sh。" );
        _updateFailed = transform( "更新检查失败：{0}" );
        _updateSkipped = transform( "已跳过更新检查：{0}" );
        _gitCheckFailed = transform( "git 以 {0} 结束。" );
        _releaseHttpFailed = transform( "更新源返回 HTTP {0}。" );
        _releaseAvailable = transform( "Wayscriber {0} 已发布（此构建为 {1}）。发布说明：{2}" );
        _fallbackChooserFailed = transform( "回退文件选择器失败：{0}" );
        _settingsFailed = transform( "设置窗口失败：{0}" );
        _settingsIncomplete = transform( "设置窗口无法完成：{0}" );
        _aboutFailed = transform( "关于窗口失败：{0}" );
        _aboutIncomplete = transform( "关于窗口无法完成：{0}" );
        _folderOpenFailed = transform( "无法打开截图文件夹：{0}" );
        _drawingsUnavailable = transform( "绘图不可用：{0}。原始截图仍可用" );
        _captureSaved = transform( "已保存 {0}" );
        _replayCopied = transform( "已保存 {0} 并已复制" );
        _replayCopyLeftAlone = transform( "已保存 {0}；期间复制了其他内容，因此未更改剪贴板" );
        _replayCopyFailed = transform( "已保存 {0}，但无法复制" );
        _copiedRegion = transform( "已复制 {0} × {1}" );
        _screenshotSaveFailed = transform( "无法保存截图：{0}" );
        _pdfSaveFailed = transform( "无法保存 PDF：{0}" );
        _screenshotDurabilityUnconfirmed = transform( "截图已发布，但无法确认目录持久性：{0}" );
        _pdfDurabilityUnconfirmed = transform( "PDF 已发布，但无法确认目录持久性：{0}" );
        _savedAndCopied = transform( "{0} · 截图已复制" );
        _savedAndCopyFailed = transform( "{0} · 复制到剪贴板失败；已保存的文件均已保留" );
        _freezeVerificationFailed = transform( "冻结屏幕需要此输出经过验证的截图。{0}" );
        _pdfRenderFailed = transform( "无法生成 PDF：{0}" );
        _svgRenderFailed = transform( "无法生成 SVG：{0}" );
        _recordingFailed = transform( "无法开始录制：{0}" );
        _replayEncodeFailed = transform( "无法保存回放：{0}" );
        _svgFilesSaved = transform( "已保存 {0} 个 SVG 文件" );
        _sceneExportFailed = transform( "{0}：{1}" );
        _bufferResolutionFallback = transform( "原生尺寸不可用；使用缓冲区分辨率。{0}" );
        _captureNeedsDirect = transform( "{0}。包含绘图需要直接截图；设置 capture.includeDrawings=false 以通过门户获取原始截图" );
        _recognitionLanguageMissing = transform( "Tesseract 缺少 {0} 的语言数据" );
    }

    public override string RecognitionLanguageMissing( string languages ) =>
        string.Format( CultureInfo.InvariantCulture, _recognitionLanguageMissing, languages );
}

file static class ChineseWorkerCodes
{
    internal static Dictionary<WorkerCode, string> Captions { get; } = new( )
    {
        [WorkerCode.Locked] = "已锁定",
        [WorkerCode.Conflict] = "冲突",
        [WorkerCode.InvalidExisting] = "现有文件无效",
        [WorkerCode.MissingAsset] = "资源缺失",
        [WorkerCode.AssetLimit] = "资源超限",
        [WorkerCode.InvalidDocument] = "文档无效",
        [WorkerCode.Io] = "读写错误",
        [WorkerCode.TooLarge] = "大小超限",
        [WorkerCode.FileSizeCap] = "超出文件大小上限",
        [WorkerCode.DiskFull] = "磁盘已满",
        [WorkerCode.NotPermitted] = "没有权限",
        [WorkerCode.FolderMissing] = "文件夹不存在",
        [WorkerCode.DestinationExists] = "目标已存在",
        [WorkerCode.SourceChanged] = "源已更改",
        [WorkerCode.SavedNotFlushed] = "已保存但未刷新",
        [WorkerCode.SaveFailed] = "保存失败",
        [WorkerCode.LoadFailed] = "加载失败",
        [WorkerCode.InvalidName] = "名称无效",
        [WorkerCode.Start] = "启动",
        [WorkerCode.Timeout] = "超时",
        [WorkerCode.Canceled] = "已取消",
        [WorkerCode.OutputLimit] = "输出超限",
        [WorkerCode.Input] = "输入",
        [WorkerCode.OutputUnknown] = "输出未知",
        [WorkerCode.IncompleteGeometry] = "几何信息不完整",
        [WorkerCode.ViewportNotFullOutput] = "视口未覆盖整个输出",
        [WorkerCode.LayoutAmbiguous] = "显示器布局不明确",
        [WorkerCode.OverlappingOutputs] = "输出相互重叠"
    };
}

file static class ChineseWorkerMessages
{
    internal static IReadOnlyDictionary<WorkerNoticeId, string> Captions { get; } = new Dictionary<WorkerNoticeId, string>( )
    {
        [WorkerNoticeId.ClipboardHelperMissing] = "请安装 wl-clipboard（wl-copy 和 wl-paste）以使用剪贴板复制粘贴",
        [WorkerNoticeId.NotificationHelperMissing] = "请安装 notify-send 以显示桌面通知",
        [WorkerNoticeId.FeatureUnavailable] = "此功能暂不可用",
        [WorkerNoticeId.KeyboardEmergencyKeys] = "键盘布局不可用；使用原始应急按键。",
        [WorkerNoticeId.KeyboardFallback] = "键盘布局不可用；使用美式回退布局。",
        [WorkerNoticeId.KeyboardPreviousLayout] = "键盘布局不可用；保留原键盘布局。",
        [WorkerNoticeId.NoDirectCaptureReason] = "无直接截图",
        [WorkerNoticeId.ImageImportUnavailable] = "无法导入图像",
        [WorkerNoticeId.SessionOperationUnavailable] = "无法操作命名会话",
        [WorkerNoticeId.PageImageReloadUnavailable] = "无法重新加载页面图像",
        [WorkerNoticeId.SessionDurabilityWarning] = "会话已保存，但目录刷新失败；无法确认持久性。",
        [WorkerNoticeId.SessionConflictSaved] = "已保存冲突副本；原会话已保留。",
        [WorkerNoticeId.VisualBlur] = "模糊",
        [WorkerNoticeId.VisualPixelate] = "像素化",
        [WorkerNoticeId.NativeCaptureDisabled] = "直接截图已关闭",
        [WorkerNoticeId.NativeCaptureUnavailable] = "合成器未提供直接截图协议",
        [WorkerNoticeId.NativeCaptureOutputChanged] = "截图期间输出已更改",
        [WorkerNoticeId.NativeCaptureOverlayClosed] = "截图期间叠层已关闭",
        [WorkerNoticeId.NativeCaptureTimeout] = "桌面截图超时",
        [WorkerNoticeId.NativeCaptureNoOutput] = "叠层没有可截图的输出",
        [WorkerNoticeId.NativeShmUnsupported] = "无可接受的共享内存格式",
        [WorkerNoticeId.NativeTransformUnknown] = "未知变换",
        [WorkerNoticeId.NativeBufferSizeInvalid] = "缓冲区大小不可用",
        [WorkerNoticeId.NativeBufferStrideInvalid] = "缓冲区大小或步幅不可用",
        [WorkerNoticeId.NativeSessionStopped] = "会话已停止",
        [WorkerNoticeId.NativeFrameFailed] = "帧处理失败",
        [WorkerNoticeId.NativeAttemptTimeout] = "超时",
        [WorkerNoticeId.CaptureSessionBusMissing] = "没有可用的 D-Bus 会话总线",
        [WorkerNoticeId.UpdateSourceRevisionMissing] = "无法检查更新：此构建未记录源代码版本。",
        [WorkerNoticeId.UpdateSourceCheckoutMissing] = "无法检查更新：未找到生成此构建的源代码检出目录。",
        [WorkerNoticeId.UpdateDisabled] = "本次运行已禁用更新检查。",
        [WorkerNoticeId.UpdateNoMain] = "仓库没有 main 分支。",
        [WorkerNoticeId.ReleaseUrlInvalid] = "更新源 URL 必须使用 HTTPS，且不含凭据、查询或片段。",
        [WorkerNoticeId.ReleaseDocumentEmpty] = "发布文档为空。",
        [WorkerNoticeId.ReleaseFeedUnreadable] = "无法读取更新源（离线、超时或元数据无效）。",
        [WorkerNoticeId.ReleaseVersionInvalid] = "发布版本或构建版本无效。",
        [WorkerNoticeId.ReleaseNoneEligible] = "没有符合条件的已发布版本。",
        [WorkerNoticeId.PortalScreenshotRefused] = "桌面门户拒绝截图",
        [WorkerNoticeId.FileChooserNotOpened] = "桌面文件选择器未打开",
        [WorkerNoticeId.FileChooserIncomplete] = "桌面文件选择器无法完成",
        [WorkerNoticeId.FileChooserSelectionInvalid] = "选择器未返回单个本地文件",
        [WorkerNoticeId.SessionBusMissing] = "没有会话总线",
        [WorkerNoticeId.FileManagerNotOpened] = "文件管理器未打开文件夹",
        [WorkerNoticeId.FolderNotOpened] = "无法打开文件夹",
        [WorkerNoticeId.FallbackChooserInvalid] = "回退文件选择器未返回有效结果",
        [WorkerNoticeId.SettingsCanceled] = "设置已取消",
        [WorkerNoticeId.AboutCanceled] = "关于已取消",
        [WorkerNoticeId.ShapeClipboardFormatUnsupported] = "不支持剪贴板中的形状格式",
        [WorkerNoticeId.ShapeClipboardDamaged] = "剪贴板包含损坏的形状或图像资源",
        [WorkerNoticeId.ShapeClipboardObjectLimit] = "选区超出剪贴板对象数量上限",
        [WorkerNoticeId.ShapeClipboardByteLimit] = "选区超出剪贴板字节数上限",
        [WorkerNoticeId.ClipboardSingleLocalImageRequired] = "请只复制一个本地图像文件以粘贴",
        [WorkerNoticeId.ReviewCanvasNative] = "画布 · 原生输出",
        [WorkerNoticeId.ReviewCanvasBuffer] = "画布 · 缓冲区分辨率",
        [WorkerNoticeId.ReviewAnnotatedNative] = "带标注的屏幕 · 原生输出",
        [WorkerNoticeId.ReviewAnnotatedBuffer] = "带标注的屏幕 · 缓冲区分辨率",
        [WorkerNoticeId.ReviewRegion] = "区域截图",
        [WorkerNoticeId.ReviewRegionDrawings] = "包含绘图的区域截图",
        [WorkerNoticeId.ScreenshotUnavailable] = "截图不可用",
        [WorkerNoticeId.ScreenshotIncomplete] = "截图不完整或不符合预期原生尺寸",
        [WorkerNoticeId.CaptureDisplayBusy] = "上一次显示器截图仍在完成中",
        [WorkerNoticeId.CaptureDisplayChanged] = "所选显示器已更改或不再可用",
        [WorkerNoticeId.CaptureTargetClosed] = "Windows 已关闭所选截图目标",
        [WorkerNoticeId.CaptureDeviceLost] = "截图期间图形设备停止响应",
        [WorkerNoticeId.CaptureFrameUnusable] = "Windows 返回了空白、受保护或无法使用的截图",
        [WorkerNoticeId.CaptureWindowsNotExcluded] = "无法将本应用的窗口排除在截图之外",
        [WorkerNoticeId.CaptureRegionAlignmentRequired] = "区域截图需要绘图叠层覆盖整个所选显示器",
        [WorkerNoticeId.ScreenshotEmpty] = "截图为空",
        [WorkerNoticeId.PdfEmpty] = "PDF 为空",
        [WorkerNoticeId.ScreenshotNamesExhausted] = "所有用于避免截图重名的文件名均已占用",
        [WorkerNoticeId.PdfNamesExhausted] = "所有用于避免 PDF 重名的文件名均已占用",
        [WorkerNoticeId.ScreenshotCopied] = "截图已复制",
        [WorkerNoticeId.ScreenshotCopyFailed] = "复制到剪贴板失败；已保存的文件均已保留",
        [WorkerNoticeId.DirectCaptureUnavailable] = "直接截图不可用",
        [WorkerNoticeId.RegionUsesOverlayPicker] = "请在叠层中选择区域",
        [WorkerNoticeId.ActiveWindowNotLocated] = "无法在逻辑坐标中定位当前窗口",
        [WorkerNoticeId.ScreenCaptureInexact] = "无法精确截取屏幕",
        [WorkerNoticeId.FreezeDirectUnavailable] = "合成器未提供直接截图",
        [WorkerNoticeId.FreezeReadInexact] = "读取不精确",
        [WorkerNoticeId.DesktopBackgroundUnavailable] = "无法截取桌面背景",
        [WorkerNoticeId.PortalDesktopLayoutUnknown] = "门户图像与桌面布局不匹配，无法缩放或识别屏幕文字",
        [WorkerNoticeId.PortalZoomLowerResolution] = "缩放图像的分辨率低于屏幕",
        [WorkerNoticeId.DesktopBackgroundTimeout] = "桌面背景截图超时",
        [WorkerNoticeId.FrozenExportUnreliable] = "无法可靠导出冻结的缩放图像。请退出缩放后重新导出。",
        [WorkerNoticeId.FrozenCaptureUnreliable] = "无法可靠截取冻结的缩放图像。请退出缩放后重新截图。",
        [WorkerNoticeId.DesktopEncodeFailed] = "无法编码桌面截图",
        [WorkerNoticeId.ExportDesktopMismatch] = "桌面截图与预期栅格不符",
        [WorkerNoticeId.MissingSceneImage] = "图像缺失；请重试或移除页面",
        [WorkerNoticeId.MissingObjectImage] = "图像缺失；请重试或移除对象",
        [WorkerNoticeId.ExportSceneGone] = "待导出的页面已不存在",
        [WorkerNoticeId.JpegTooManyBytes] = "未添加图像：JPEG 超出 32 MiB 上限",
        [WorkerNoticeId.JpegDamaged] = "未添加图像：JPEG 文件损坏或不完整",
        [WorkerNoticeId.PngAnimated] = "未添加图像：不支持动态 PNG",
        [WorkerNoticeId.PngIncomplete] = "未添加图像：PNG 文件不完整",
        [WorkerNoticeId.PngTooManyBytes] = "未添加图像：PNG 超出 32 MiB 上限",
        [WorkerNoticeId.ImageTooLarge] = "未添加图像：图像超出 1600 万像素或单边 16384 像素的上限",
        [WorkerNoticeId.ImageNotPng] = "未添加图像：请选择 PNG 文件",
        [WorkerNoticeId.ImageNotUpright] = "未添加图像：请先将图像保存为正向再导入",
        [WorkerNoticeId.PngUnsupported] = "未添加图像：不支持此 PNG 编码",
        [WorkerNoticeId.PngDamaged] = "未添加图像：PNG 文件损坏或无效",
        [WorkerNoticeId.ImageReadFailed] = "未添加图像：无法在单张图像限制内读取所选图像",
        [WorkerNoticeId.PortalCaptureFailed] = "桌面门户无法截取屏幕",
        [WorkerNoticeId.PortalScreenshotEmpty] = "桌面门户返回了空截图",
        [WorkerNoticeId.PortalScreenshotNotLocal] = "桌面门户未返回本地截图",
        [WorkerNoticeId.CaptureCanceled] = "截图已取消",
        [WorkerNoticeId.SelectionImageCopied] = "选区图像已复制",
        [WorkerNoticeId.ClipboardTextMissing] = "剪贴板没有可粘贴的文本",
        [WorkerNoticeId.ClipboardTextTooLarge] = "剪贴板文本超出大小限制",
        [WorkerNoticeId.SystemClipboardBusy] = "系统剪贴板正忙",
        [WorkerNoticeId.ClipboardPublicationUncertain] = "复制可能已完成。重试前请检查剪贴板。",
        [WorkerNoticeId.ClipboardCopyFailed] = "复制到剪贴板失败；请重试",
        [WorkerNoticeId.SelectionCopyFailed] = "无法复制选区图像",
        [WorkerNoticeId.ClipboardPasteUnavailable] = "剪贴板没有 Wayscriber 可粘贴的内容",
        [WorkerNoticeId.ImageInsertFailed] = "无法插入此图像",
        [WorkerNoticeId.ImportFailed] = "PNG 导入失败",
        [WorkerNoticeId.OriginalSessionBusy] = "原会话正由另一个 Wayscriber 实例使用",
        [WorkerNoticeId.OriginalImageMissing] = "原图像资源仍然缺失或损坏",
        [WorkerNoticeId.RestoredImageMismatch] = "恢复的图像与已存元数据不符",
        [WorkerNoticeId.ImportCanceled] = "导入已取消",
        [WorkerNoticeId.PageImageUnavailable] = "此页面没有可重试的图像",
        [WorkerNoticeId.SettingsClosed] = "设置已关闭",
        [WorkerNoticeId.AboutClosed] = "关于已关闭",
        [WorkerNoticeId.CaptureFolderOpened] = "截图文件夹已打开",
        [WorkerNoticeId.AboutCompanionMissing] = "此应用程序包中缺少关于配套程序",
        [WorkerNoticeId.SettingsCompanionMissing] = "此应用程序包中缺少设置应用",
        [WorkerNoticeId.DesktopCaptureMismatch] = "桌面截图与此输出不符；未添加遮盖",
        [WorkerNoticeId.DesktopCaptureFailed] = "桌面背景截图失败",
        [WorkerNoticeId.DesktopFreezeBusy] = "桌面冻结正忙；请重试",
        [WorkerNoticeId.DesktopDecodeFailed] = "无法解码桌面截图",
        [WorkerNoticeId.FrozenScreenMissing] = "冻结的屏幕已不可用",
        [WorkerNoticeId.FrozenScreenUnreadable] = "无法读取冻结的屏幕",
        [WorkerNoticeId.FrozenScreenCropFailed] = "无法裁剪冻结的屏幕",
        [WorkerNoticeId.CapturedImageInsertFailed] = "无法插入截取的图像",
        [WorkerNoticeId.ScreenColorUnavailable] = "无法从屏幕取色",
        [WorkerNoticeId.ClipboardReadFailed] = "无法读取剪贴板",
        [WorkerNoticeId.ClipboardPngMissing] = "剪贴板没有可用的 PNG 图像",
        [WorkerNoticeId.RecognitionNoPixels] = "该选区没有屏幕像素",
        [WorkerNoticeId.RecognitionEngineMissing] = "请安装 Tesseract 以复制屏幕文字",
        [WorkerNoticeId.RecognitionLanguageDataUnavailable] = "Tesseract 缺少所选文字语言的数据",
        [WorkerNoticeId.RecognitionRegionTooLarge] = "请选择较小的区域来复制屏幕文字",
        [WorkerNoticeId.RecognitionTimeout] = "文字识别超时",
        [WorkerNoticeId.RecognitionTooMuchText] = "该区域的文字过多，无法复制",
        [WorkerNoticeId.RecognitionClipboardFailed] = "文字已识别，但复制到剪贴板失败；复制需要 wl-clipboard",
        [WorkerNoticeId.RecognitionFailed] = "文字识别失败",
        [WorkerNoticeId.TooManyOperations] = "正在进行的操作过多",
        [WorkerNoticeId.OperationCanceled] = "操作已取消",
        [WorkerNoticeId.OperationTimeout] = "操作超时",
        [WorkerNoticeId.OperationFailed] = "操作失败；绘图已保留",
        [WorkerNoticeId.PngExportFailed] = "PNG 导出失败",
        [WorkerNoticeId.PdfExportFailed] = "PDF 导出失败",
        [WorkerNoticeId.SvgExportFailed] = "SVG 导出失败",
        [WorkerNoticeId.SvgPagesKept] = "SVG 导出已停止：{0}。已保存的页面保留在 {1}：{2}",
        [WorkerNoticeId.ExportNameTaken] = "导出期间，所选名称下出现了另一个文件，该文件未被替换。请重新导出并选择其他名称。",
        [WorkerNoticeId.FfmpegMissing] = "请安装 ffmpeg 以保存回放",
        [WorkerNoticeId.VideoEncoderMissing] =
            "已安装的 ffmpeg 没有可生成 MP4 的 H.264 编码器（例如 libx264）。请将回放保存为 GIF，或安装带有该编码器的 ffmpeg。",
        [WorkerNoticeId.RecorderMissing] = "请安装 gpu-screen-recorder 以录制屏幕",
        [WorkerNoticeId.RecordingCancelled] = "已取消录制",
        [WorkerNoticeId.RecordingFinishedEmpty] = "录制内容为空",
        [WorkerNoticeId.PopplerMissing] = "请安装 Poppler（pdftoppm 和 pdfinfo）以导入 PDF",
        [WorkerNoticeId.PdfPasswordProtected] = "此 PDF 受密码保护",
        [WorkerNoticeId.PdfDamaged] = "无法读取此 PDF",
        [WorkerNoticeId.SessionOperationCanceled] = "会话操作已取消",
        [WorkerNoticeId.OpenSessionCanceled] = "打开会话已取消",
        [WorkerNoticeId.CurrentSessionSaveFailed] = "无法保存当前会话",
        [WorkerNoticeId.DirectOverlayHidden] = "叠层未显示",
        [WorkerNoticeId.DirectOverlayClosed] = "叠层已关闭",
        [WorkerNoticeId.DirectBusy] = "已有其他直接截图正在进行",
        [WorkerNoticeId.AcquisitionStopping] = "上一次获取操作仍在停止中",
        [WorkerNoticeId.ScreenshotFormatUnsupported] = "截图格式必须为 PNG 或 JPEG",
        [WorkerNoticeId.AcquisitionCanceled] = "获取操作在呈现透明帧前已取消",
        [WorkerNoticeId.RecordingSavedUnconfirmed] = "录制已保存，但无法确认文件夹已写入磁盘。",
        [WorkerNoticeId.RecordingSavedUnconfirmedCopyKept] = "录制已保存，但无法确认文件夹已写入磁盘。已保留一份副本，之后会再次提供。",
        [WorkerNoticeId.ReplaySavedUnconfirmed] = "回放已保存，但无法确认文件夹已写入磁盘。",
        [WorkerNoticeId.DamagedCopiesDeleted] = "已删除列出的损坏副本，并清理不再使用的图像。",
        [WorkerNoticeId.DamagedCopyImagesKept] = "已删除列出的损坏副本。清理未能完成，部分图像仍保留在磁盘上。",
        [WorkerNoticeId.DamagedCopiesDeleteFailed] = "清理未完成，部分副本或图像可能仍被保留。请重新查看。",
        [WorkerNoticeId.DamagedCopyDeletionUnconfirmed] = "无法确认清理结果；副本或图像可能仍被保留，或在系统崩溃后重新出现。",
        [WorkerNoticeId.ProcessExit] = "退出码 {0}"
    };
}
