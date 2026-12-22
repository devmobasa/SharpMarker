namespace SharpMarker.App;

internal sealed class SimplifiedChineseWayscriberText( ) : WayscriberText( new Dictionary<WayscriberCaption, string>
{
    [WayscriberCaption.Help] = """
                              --import-wayscriber [--dry-run]  导入 Wayscriber 设置和已保存的内容；使用 --dry-run 预览。
                              --language auto|en|zh-CN        仅设置本次运行的界面语言，不更改已保存的设置。
                              --verbose, -v                  显示每项导入映射和缺失的目录条目。
                              """,
    [WayscriberCaption.InvalidLanguage] = "--language 需要 auto、en 或 zh-CN。",
    [WayscriberCaption.Capabilities] = "--runtime-capabilities：请使用 --doctor --json。",
    [WayscriberCaption.ImportOptions] = "--import-wayscriber 仅接受 --dry-run、--verbose 和 --language；请单独运行其他命令。",
    [WayscriberCaption.DryRunOnly] = "--dry-run 需要 --import-wayscriber。",
    [WayscriberCaption.Summary] = "已导入 {0} 个会话和 {1} 个形状。",
    [WayscriberCaption.Preview] = "将导入 {0} 个会话和 {1} 个形状；未更改任何文件。",
    [WayscriberCaption.Failure] = "导入未能完成。请检查无效条目后重试。",
    [WayscriberCaption.Mapped] = "已映射",
    [WayscriberCaption.Skipped] = "已跳过",
    [WayscriberCaption.Unknown] = "未知",
    [WayscriberCaption.Invalid] = "无效",
    [WayscriberCaption.Existing] = "已导入过",
    [WayscriberCaption.Details] = "有关跳过的设置和对象，请参阅 docs/wayscriber-compatibility.md。现有的已保存内容会保留。",
    [WayscriberCaption.ControlOverrides] = "控制请求不能与覆盖层选项组合使用；请使用 --active 设置启动选项，或使用 --toggle --frozen 冻结显示。",
    [WayscriberCaption.SessionFile] = "--session-file：请先使用 --import-wayscriber，再用 --session 打开导入的会话。",
    [WayscriberCaption.Missing] = "缺失",
    [WayscriberCaption.MissingSummary] = "缺失：{0} 个目录条目指向已不存在的文件。",
    [WayscriberCaption.Settings] = "设置",
    [WayscriberCaption.Keybindings] = "快捷键",
    [WayscriberCaption.Sessions] = "会话",
    [WayscriberCaption.ShapeCount] = "{0} 个形状",
    [WayscriberCaption.TranslatedColor] = "已读取本地化颜色名称：{0}",
    [WayscriberCaption.FileAccess] = "无法读写此文件或目录。请检查权限和文件类型。",
    [WayscriberCaption.InvalidData] = "源数据不受支持、格式错误或超出范围。",
    [WayscriberCaption.ShutdownUnconfirmed] = "无法确认 Wayscriber 是否已关闭。",
    [WayscriberCaption.DestinationFailed] = "无法读写目标路径，即此版本的文件。源文件没有问题。请运行 wayscriber --check-config，并检查权限和可用空间。",
    [WayscriberCaption.DestinationLinked] = "未导入任何内容。{0} 经由符号链接指向 {1}。请改用真实的文件或文件夹后重试。",
    [WayscriberCaption.DestinationOverlaps] = "未导入任何内容。此版本的保存位置 {0} 与导入源 {1} 重叠。请移动导入源后重试。"
} );
