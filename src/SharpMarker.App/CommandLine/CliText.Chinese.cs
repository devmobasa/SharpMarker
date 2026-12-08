namespace SharpMarker.App;

internal sealed class SimplifiedChineseCliText( ) : CliText( new Dictionary<CliCaption, string>
{
    [CliCaption.UsageNext] = "运行 wayscriber --help 查看帮助和可用选项。",
    [CliCaption.NoDaemon] = "Wayscriber 未运行。运行 wayscriber --daemon，或用 wayscriber --install-service 设置服务。",
    [CliCaption.StopUnconfirmed] = "运行 wayscriber --doctor 查看实例是否仍在运行。",
    [CliCaption.StopBeforeRetry] = "先运行 wayscriber --stop，再重试。",
    [CliCaption.SeeDoctor] = "运行 wayscriber --doctor 查看详情。",
    [CliCaption.CheckConfiguration] = "请打开“设置”来检查配置。",
    [CliCaption.SetupNext] = "运行 wayscriber --doctor，或打开“设置 › 系统 › 后台”查看设置状态。",
    [CliCaption.SettingsBackground] = "后台模式已禁用。请在“设置 › 系统 › 后台”中启用。",
    [CliCaption.SessionNotFound] = "未更改会话名称。最近会话列表中没有此文件。请在“设置 › 系统 › 会话”中查找其路径。",
    [CliCaption.SessionNext] = "运行 wayscriber --session-info 查看已保存的会话。",
    [CliCaption.UpdateFailed] = "已跳过更新检查：无法读取配置。",
    [CliCaption.SessionInfoFailed] = "无法读取已保存的会话（{0}）。请打开“设置 › 系统 › 会话”查看。"
} );
