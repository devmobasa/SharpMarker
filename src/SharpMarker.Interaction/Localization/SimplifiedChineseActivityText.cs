using System.Globalization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseActivityText : ActivityText
{
    private readonly Func<string, string> _text;

    public SimplifiedChineseActivityText( Func<string, string>? transform = null ) : base( transform, NameCaptions, StateCaptions, PdfCaptions ) =>
        _text = transform ?? (static value => value);

    public override string Title => _text( "活动" );

    public override string Empty => _text( "暂无操作" );

    public override string Now => _text( "刚刚" );

    public override string NeedsVisibleChrome => _text( "离开演示、专注或穿透模式以查看活动" );

    public override string Retry => _text( "重试" );

    public override string Minutes( int minutes ) => string.Format( CultureInfo.InvariantCulture, _text( "{0} 分" ), minutes );

    public override string Progress( int done, int total ) => string.Format( CultureInfo.InvariantCulture, _text( "第 {0}/{1} 页" ), done, total );

    public override string Segment( int running, int unread ) =>
        string.Format( CultureInfo.InvariantCulture, _text( "活动 {0}{1}" ), running > 0 ? running : unread, unread > 0 ? " ●" : "" );

    public override string Svg( bool wholeBoard ) => _text( wholeBoard ? "SVG · 当前画板" : "SVG · 当前页面" );

    public override string Screenshot( string area ) => area switch
    {
        "region" => _text( "截图 · 区域" ),
        "window" => _text( "截图 · 窗口" ),
        _ => _text( "截图 · 全屏" )
    };

    private static readonly Dictionary<OperationSlot, string> NameCaptions = new( )
    {
        [OperationSlot.Capture] = "截图",
        [OperationSlot.Export] = "导出图像",
        [OperationSlot.Review] = "预览图像",
        [OperationSlot.ReviewDelivery] = "保存预览图像",
        [OperationSlot.ReviewCut] = "准备图像裁剪",
        [OperationSlot.Import] = "导入图像",
        [OperationSlot.ShapeClipboard] = "绘图剪贴板",
        [OperationSlot.BackgroundDecode] = "页面图像",
        [OperationSlot.ObjectDecode] = "对象图像",
        [OperationSlot.ZoomFreeze] = "冻结屏幕",
        [OperationSlot.RedactionFreeze] = "准备遮挡",
        [OperationSlot.ColorSample] = "取色",
        [OperationSlot.ColorCopy] = "复制颜色",
        [OperationSlot.ColorPaste] = "粘贴颜色",
        [OperationSlot.TextCopy] = "复制文字",
        [OperationSlot.TextPaste] = "粘贴文字",
        [OperationSlot.SessionFile] = "会话文件",
        [OperationSlot.Configurator] = "设置",
        [OperationSlot.About] = "关于",
        [OperationSlot.TextRecognition] = "复制屏幕文字",
        [OperationSlot.CaptureFolder] = "打开截图文件夹",
        [OperationSlot.UpdateCheck] = "检查更新",
        [OperationSlot.ReplayExport] = "保存回放",
        [OperationSlot.PdfImport] = "导入 PDF",
        [OperationSlot.RecordingStart] = "开始录制",
        [OperationSlot.RecordingFinish] = "保存录制",
        [OperationSlot.TrayLink] = "打开链接"
    };

    private static readonly Dictionary<ActivityState, string> StateCaptions = new( )
    {
        [ActivityState.Running] = "正在运行",
        [ActivityState.Done] = "完成",
        [ActivityState.Failed] = "失败",
        [ActivityState.Cancelled] = "已取消"
    };

    private static readonly Dictionary<PdfScope, string> PdfCaptions = new( )
    {
        [PdfScope.All] = "PDF · 所有画板",
        [PdfScope.Board] = "PDF · 当前画板",
        [PdfScope.Page] = "PDF · 当前页面"
    };
}
