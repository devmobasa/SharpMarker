using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class FeedbackText
{
    public required IReadOnlyDictionary<ResultTextKey, string> Results { get; init; }

    public required string CopyPath { get; init; }

    public required string OpenFolder { get; init; }

    public required string Undo { get; init; }

    public required string Restore { get; init; }

    public required string Exit { get; init; }

    public required string Clear { get; init; }

    public required string LiveDesktop { get; init; }

    public required string Settings { get; init; }

    public required string Shortcuts { get; init; }

    public required string Edit { get; init; }

    public required string PathCopied { get; init; }

    public required string Cancel { get; init; }

    public required string ClosePanel { get; init; }

    public required string EnterNumber { get; init; }

    public required string ItemUnavailable { get; init; }

    public required string WrapWidth { get; init; }

    public required string RecoveriesFormat { get; init; }

    internal string Format( ResultTextKey key, string value ) =>
        string.Format( CultureInfo.InvariantCulture, Results[key], value );

    public string OutsideCommand( string label, bool agent ) =>
        Format( agent ? ResultTextKey.ExternalAgent : ResultTextKey.ExternalCli, label );

    public string Recoveries( int count ) =>
        string.Format( CultureInfo.InvariantCulture, RecoveriesFormat, count );

    public static FeedbackText English { get; } = new( )
    {
        Results = new Dictionary<ResultTextKey, string>
        {
            [ResultTextKey.ExternalCli] = "From the command line: {0}",
            [ResultTextKey.ExternalAgent] = "From an agent: {0}",
            [ResultTextKey.RemoteControlDisabled] = "Turn on Allow scripts and agents to control Wayscriber in Settings › System › Daemon.",
            [ResultTextKey.CommandValueRequired] = "This command needs a value. Pass value=… after the command name.",
            [ResultTextKey.CommandValueUnexpected] = "This command does not take a value.",
            [ResultTextKey.InvalidCommandValue] = "Invalid command value: {0}",
            [ResultTextKey.CommandTargetMissing] = "No target matched {0}.",
            [ResultTextKey.CommandTargetAmbiguous] = "Several targets matched {0}. Use one of the IDs below.",
            [ResultTextKey.ShowAgain] = "Show again",
            [ResultTextKey.SetupCheck] = "Setup check",
            [ResultTextKey.OpenRecovery] = "Open recovery copy",
            [ResultTextKey.GoLive] = "Go live",
            [ResultTextKey.RecentRestored] = "Restored to recent sessions"
        }.ToFrozenDictionary( ),
        CopyPath = "Copy path",
        OpenFolder = "Open folder",
        Undo = "Undo",
        Restore = "Restore",
        Exit = "Exit",
        Clear = "Clear",
        LiveDesktop = "Live desktop",
        Settings = "Settings",
        Shortcuts = "Shortcuts",
        Edit = "Edit",
        PathCopied = "Path copied",
        Cancel = "Cancel",
        ClosePanel = "Close the open panel first",
        EnterNumber = "Enter a number",
        ItemUnavailable = "This item is unavailable",
        WrapWidth = "Wrap width · double-click clears",
        RecoveriesFormat = "{0} recovery copies found · Dismiss all"
    };

    public static FeedbackText SimplifiedChinese { get; } = new( )
    {
        Results = new Dictionary<ResultTextKey, string>
        {
            [ResultTextKey.ExternalCli] = "来自命令行：{0}",
            [ResultTextKey.ExternalAgent] = "来自代理：{0}",
            [ResultTextKey.RemoteControlDisabled] = "请在设置 › 系统 › 守护进程中开启“允许脚本和代理控制 Wayscriber”。",
            [ResultTextKey.CommandValueRequired] = "此命令需要一个值。请在命令名后加上 value=… 。",
            [ResultTextKey.CommandValueUnexpected] = "此命令不接受值。",
            [ResultTextKey.InvalidCommandValue] = "无效的命令值：{0}",
            [ResultTextKey.CommandTargetMissing] = "没有与 {0} 匹配的目标。",
            [ResultTextKey.CommandTargetAmbiguous] = "有多个目标与 {0} 匹配。请使用下列 ID 之一。",
            [ResultTextKey.ShowAgain] = "重新显示",
            [ResultTextKey.SetupCheck] = "检查安装",
            [ResultTextKey.OpenRecovery] = "打开恢复副本",
            [ResultTextKey.GoLive] = "恢复实时画面",
            [ResultTextKey.RecentRestored] = "已恢复到最近会话"
        }.ToFrozenDictionary( ),
        CopyPath = "复制路径",
        OpenFolder = "打开文件夹",
        Undo = "撤销",
        Restore = "恢复",
        Exit = "退出",
        Clear = "清空",
        LiveDesktop = "实时桌面",
        Settings = "设置",
        Shortcuts = "快捷键",
        Edit = "编辑",
        PathCopied = "路径已复制",
        Cancel = "取消",
        ClosePanel = "请先关闭已打开的面板",
        EnterNumber = "请输入数字",
        ItemUnavailable = "此项目不可用",
        WrapWidth = "换行宽度 · 双击清除",
        RecoveriesFormat = "找到 {0} 份恢复副本 · 全部关闭"
    };
}
