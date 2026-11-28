using System.Collections.Frozen;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseBackgroundText : BackgroundText
{
    public override IReadOnlyDictionary<SetupFileState, string> FileStates { get; } = new Dictionary<SetupFileState, string>
    {
        [SetupFileState.UndoPending] = "缺失（等待撤销）",
        [SetupFileState.NotInstalled] = "未安装",
        [SetupFileState.Unmanaged] = "已存在（不由安装程序管理）",
        [SetupFileState.Installed] = "已安装",
        [SetupFileState.Changed] = "已更改（备份已保留）"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<SetupResultKind, string> Results { get; } = new Dictionary<SetupResultKind, string>
    {
        [SetupResultKind.ServiceStarted] = "服务已安装、启用并启动。",
        [SetupResultKind.Installed] = "已安装：{0}",
        [SetupResultKind.AlreadyRemoved] = "已移除：{0}",
        [SetupResultKind.RemovedRestored] = "已移除并恢复先前的设置：{0}"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<SetupFailureKind, string> Failures { get; } = new Dictionary<SetupFailureKind, string>
    {
        [SetupFailureKind.Masked] = "服务已屏蔽。安装前请明确解除屏蔽。",
        [SetupFailureKind.UnownedFile] = "没有安装备份；拒绝移除非本程序所有的文件：{0}",
        [SetupFailureKind.UnmanagedService] = "现有服务不由 Wayscriber 管理。安装前请明确处理；服务文件及启用链接已保留原样。",
        [SetupFailureKind.NotRestorable] = "无法自动恢复服务状态。安装前请禁用并停止服务；备份已保留。",
        [SetupFailureKind.InvalidSavedState] = "保存的服务状态无效；备份已保留。",
        [SetupFailureKind.ProcessFailed] = "systemctl --user {1} 失败（{2}）：{3} 安装可能仅部分完成；备份已保留。修正错误后请重复此操作。",
        [SetupFailureKind.ChangedTemplates] = "安装已更改的集成文件前，请移除现有安装。备份已保留：{0}",
        [SetupFailureKind.ChangedFile] = "已安装的文件发生变化；拒绝覆盖。备份已保留：{0}",
        [SetupFailureKind.UnexpectedBackupContents] = "备份内容未知；拒绝更改安装：{0}",
        [SetupFailureKind.IncompleteBackup] = "安装备份不完整：{0}",
        [SetupFailureKind.ControlCharacters] = "集成路径不能包含控制字符。",
        [SetupFailureKind.UnsafePath] = "集成路径不能经过符号链接：{0}",
        [SetupFailureKind.NotRegularFile] = "需要常规集成文件：{0}"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<ProcessFailure, string> ProcessFailures { get; } = new Dictionary<ProcessFailure, string>
    {
        [ProcessFailure.Start] = "启动",
        [ProcessFailure.Timeout] = "超时",
        [ProcessFailure.Canceled] = "已取消",
        [ProcessFailure.OutputLimit] = "输出超限",
        [ProcessFailure.Input] = "输入"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<string, string> ServiceStates { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["not-found"] = "未找到",
        ["active"] = "活动",
        ["inactive"] = "非活动",
        ["failed"] = "失败",
        ["activating"] = "正在激活",
        ["deactivating"] = "正在停用",
        ["reloading"] = "正在重新加载",
        ["enabled"] = "已启用",
        ["enabled-runtime"] = "已临时启用",
        ["disabled"] = "已禁用",
        ["static"] = "静态",
        ["masked"] = "已屏蔽",
        ["masked-runtime"] = "已临时屏蔽",
        ["indirect"] = "间接启用",
        ["linked"] = "已链接",
        ["linked-runtime"] = "已临时链接",
        ["alias"] = "别名",
        ["generated"] = "已生成",
        ["transient"] = "临时",
        ["bad"] = "无效"
    }.ToFrozenDictionary( StringComparer.Ordinal );
}
