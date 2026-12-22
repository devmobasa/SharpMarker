namespace SharpMarker.Services.Diagnostics;

public sealed partial class SimplifiedChineseDoctorText : DoctorText
{
    public override string CommandRefusal( ReceivedCommandRefusal refusal ) => refusal switch
    {
        ReceivedCommandRefusal.UnknownCommand => "未知或不可用的命令",
        ReceivedCommandRefusal.Stopping => "后台服务正在停止",
        ReceivedCommandRefusal.QueueFull => "等待执行的命令过多",
        ReceivedCommandRefusal.ShortcutExpired => "快捷键会话已失效",
        ReceivedCommandRefusal.Hidden => "命令执行前，叠层已隐藏",
        ReceivedCommandRefusal.ValueRefused => "命令未接受所给的值",
        ReceivedCommandRefusal.CallerLeft => "命令执行前，请求方已停止等待",
        _ => "已拒绝"
    };

    public override string HealthSummary( int count ) => count == 0 ? "✓ Wayscriber 需要的项目均已就绪" : $"{count} 项需要查看";

    public override string CommandHistoryState( ReceivedCommandsState state ) => state switch
    {
        ReceivedCommandsState.Available => "尚未收到命令",
        ReceivedCommandsState.DaemonNotRunning => "后台服务未运行",
        ReceivedCommandsState.Unsupported => "此后台服务不支持；更新后请重新启动",
        ReceivedCommandsState.Timeout => "后台服务未在 1 秒内响应",
        _ => "无法读取收到的命令"
    };

    public override string CommandSource( ReceivedCommandSource source ) => source switch
    {
        ReceivedCommandSource.ActivationSocket => "激活套接字",
        ReceivedCommandSource.Tray => "托盘",
        _ => "门户快捷键"
    };

    public override string CommandResult( string? refusal ) => refusal is null ? "已运行" : $"已拒绝：{refusal}";
}
