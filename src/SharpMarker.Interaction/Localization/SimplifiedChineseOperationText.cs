using SharpMarker.Interaction.Operations;
namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseOperationText : OperationText
{
    private static readonly Dictionary<OperationSlot, string> LabelCaptions = new( )
    {
        [OperationSlot.Capture] = "正在获取截图…",
        [OperationSlot.Review] = "正在准备预览…",
        [OperationSlot.Import] = "正在加载图像…",
        [OperationSlot.PdfImport] = "正在打开 PDF…",
        [OperationSlot.RecordingStart] = "正在开始录制…",
        [OperationSlot.RecordingFinish] = "正在保存录制…",
        [OperationSlot.Configurator] = "正在打开配置器…",
        [OperationSlot.About] = "正在打开关于窗口…"
    };

    private static readonly Dictionary<OperationSlot, string> BusyCaptions = new( )
    {
        [OperationSlot.ShapeClipboard] = "剪贴板仍忙",
        [OperationSlot.TextRecognition] = "文字识别已在运行"
    };

    private readonly string _copying;

    private readonly string _saving;

    private readonly string _copyAndClose;

    private readonly string _saveAndClose;

    public SimplifiedChineseOperationText( Func<string, string>? transform = null )
        : base( transform, "正在处理…", "请先完成当前操作", LabelCaptions, BusyCaptions )
    {
        transform ??= static value => value;
        Activity = new SimplifiedChineseActivityText( transform );
        _copying = transform( "正在复制截图…" );
        _saving = transform( "正在保存截图…" );
        _copyAndClose = transform( "正在复制截图；完成后关闭" );
        _saveAndClose = transform( "正在保存截图；完成后关闭" );
    }

    internal override ActivityText Activity { get; }

    public override string CaptureDelivery( bool copying, bool closing )
    {
        if ( copying )
        {
            return closing ? _copyAndClose : _copying;
        }

        return closing ? _saveAndClose : _saving;
    }
}
