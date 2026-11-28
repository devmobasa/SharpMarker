using System.Globalization;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePlatformNoticesText : PlatformNoticesText
{
    private readonly string _movedToOutput;

    private readonly string _outputName;

    private static readonly Dictionary<PlatformNoticeId, string> MessageCaptions = new( )
    {
        [PlatformNoticeId.MonitorMoveBusy] = "请先完成当前操作，再移至其他显示器",
        [PlatformNoticeId.ResizeFailed] = "无法调整显示缓冲区大小；已保留原大小。",
        [PlatformNoticeId.ScaleChanged] = "显示缩放比例已更改。",
        [PlatformNoticeId.PaintFailed] = "无法绘制某个形状或预览；已保存的形状仍可编辑或移除。",
        [PlatformNoticeId.CaptureRestoreTimeout] = "等待截图恢复确认超时 · 保存继续进行"
    };

    public SimplifiedChinesePlatformNoticesText( Func<string, string>? transform = null ) : base( transform, MessageCaptions )
    {
        transform ??= static value => value;
        _movedToOutput = transform( "已移至 {0}" );
        _outputName = transform( "输出 {0}" );
    }

    public override string MovedToOutput( string? name ) => string.Format( CultureInfo.InvariantCulture, _movedToOutput, name );

    public override string OutputName( uint id ) => string.Format( CultureInfo.InvariantCulture, _outputName, id );
}
