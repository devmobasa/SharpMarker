using System.Collections.Frozen;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

public sealed partial class SavedSessionsText
{
    public static SavedSessionsText SimplifiedChinese { get; } = new( )
    {
        Title = "已存会话",
        Refresh = "刷新",
        Hint = "“重命名”“显示文件”和“移除记录”只更改最近列表。“清空已存数据”会先在会话旁保留恢复副本，再删除其文件。",
        Loading = "正在加载会话…",
        Empty = "最近列表中还没有命名会话。",
        Working = "正在处理…",
        DisplayName = "显示名称",
        SaveName = "保存名称",
        DuplicateTarget = "副本目标路径",
        Duplicate = "创建副本",
        MoveTarget = "移动目标路径",
        Move = "移动",
        Reveal = "显示文件",
        Forget = "移除记录",
        Clear = "清空已存数据",
        ClearTools = "清空工具状态",
        ConfirmClear = "确认清空",
        Cancel = "取消",
        Never = "从不",
        NoSavedFiles = "没有已存文件",
        ArtifactSeparator = "、",
        ArtifactWords = Array.AsReadOnly<string>( ["主文件", "备份", "损坏副本", "图像"] ),
        Errors = new Dictionary<SessionLibraryError, string>
        {
            [SessionLibraryError.NotInCatalogue] = "会话已不在最近列表中。",
            [SessionLibraryError.InUse] = "Wayscriber 正在使用此会话或其目标；请先在那里关闭。",
            [SessionLibraryError.InvalidName] = "使用 1–64 个字符且不含控制字符的名称。",
            [SessionLibraryError.InvalidTarget] = "请选择其他目标，并确保其文件夹已存在。",
            [SessionLibraryError.DestinationExists] = "该目标已存在会话。",
            [SessionLibraryError.Missing] = "会话文件缺失。",
            [SessionLibraryError.Unreadable] = "已存会话或其图像已损坏或缺失；已保持原样。",
            [SessionLibraryError.TooLarge] = "会话文件将超出会话设置中的“最大文件大小”。",
            [SessionLibraryError.Failed] = "无法更改会话文件。",
            [SessionLibraryError.CatalogueFailed] = "无法读写最近列表。"
        }.ToFrozenDictionary( ),
        TimesFormat = "创建于 {0} · 上次打开 {1} · 上次保存 {2}",
        ArtifactsFormat = "{0} · {1}",
        BytesFormat = "{0} B",
        KibibytesFormat = "{0:0.0} KiB",
        MebibytesFormat = "{0:0.0} MiB",
        ConfirmPromptFormat = "清空 {0} 的已存数据？会在其旁保留恢复副本。",
        ConfirmToolsPromptFormat = "将 {0} 的已存工具重置为配置默认值？画板、页面和历史记录将保留。",
        ClearedToolsFormat = "已重置 {0} 的已存工具；画板、页面和历史记录已保留。",
        RenamedFormat = "已将会话重命名为 {0}。",
        ForgotFormat = "已从最近列表中移除 {0}；未更改任何文件。",
        DuplicatedFormat = "已将 {0} 复制为 {1}。",
        MovedFormat = "已将 {0} 移动到 {1}。",
        ClearedFormat = "已清空 {0} 的已存数据；恢复副本为 {1}。",
        NothingSavedFormat = "未找到 {0} 的已存数据。",
        RevealedFormat = "已为 {0} 打开文件夹。",
        FolderMissingFormat = "会话文件夹不存在：{0}",
        RevealFailedFormat = "无法打开 {0} 的文件夹。",
        PartialFormat = "{0} 部分清理或最近列表更新未完成。",
        UnconfirmedPublicationFormat = "文件已更改，但可能未持久保存。请在重试前检查已保存的副本：{0}"
    };
}
