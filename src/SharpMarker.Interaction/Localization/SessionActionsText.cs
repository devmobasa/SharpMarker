namespace SharpMarker.Interaction.Localization;

/// <summary>Session file actions: the name prompt and its refusals.</summary>
public sealed partial class SessionActionsText
{
    public required string FinishTheCurrentOperationFirst { get; init; }

    public required string SkipTourFirst { get; init; }

    public required string SessionNameEnterToConfirmEscapeToCancel { get; init; }

    public required string ValidNameHint { get; init; }

    public required string Unavailable { get; init; }

    public required string DamagedCopiesRetained { get; init; }

    public required string ReviewDamagedCopies { get; init; }

    public required string DamagedCopiesWarning { get; init; }

    public required string DamagedCopiesSaveFirst { get; init; }

    public required string DamagedCopiesUnverified { get; init; }

    public required string KeepDamagedCopies { get; init; }

    public required string DeleteDamagedCopies { get; init; }

    public required string EnableSavingToDeleteCopies { get; init; }

    public static SessionActionsText English { get; } = new( )
    {
        Unavailable = "Session file operations are unavailable",
        FinishTheCurrentOperationFirst = "Finish the current operation first",
        SkipTourFirst = "Choose Skip tour before using this action.",
        SessionNameEnterToConfirmEscapeToCancel = "Session name · Enter to confirm · Esc to cancel",
        ValidNameHint = "Use a name of 1–64 characters without path separators",
        DamagedCopiesRetained = "Damaged copies may keep private pages and images · Review",
        ReviewDamagedCopies = "Review damaged copies…",
        DamagedCopiesWarning = "Deleting these copies may destroy the only recovery content, including other pages. This cannot be undone.",
        DamagedCopiesSaveFirst = "Your current session will be saved before these copies are deleted:",
        DamagedCopiesUnverified = "Some damaged copies could not be verified. Nothing will be deleted; refresh Session info to try again.",
        KeepDamagedCopies = "Keep copies",
        DeleteDamagedCopies = "Delete listed copies",
        EnableSavingToDeleteCopies = "Enable session saving before deleting damaged copies."
    };

    public static SessionActionsText SimplifiedChinese { get; } = new( )
    {
        Unavailable = "会话文件操作不可用",
        FinishTheCurrentOperationFirst = "请先完成当前操作",
        SkipTourFirst = "请先选择“跳过导览”，再执行此操作。",
        SessionNameEnterToConfirmEscapeToCancel = "会话名称 · Enter 确认 · Esc 取消",
        ValidNameHint = "使用 1–64 个字符的名称，不含路径分隔符",
        DamagedCopiesRetained = "损坏副本可能仍保留私密页面和图像 · 查看",
        ReviewDamagedCopies = "查看损坏副本…",
        DamagedCopiesWarning = "删除这些副本可能会失去唯一可恢复的内容，包括此会话的其他页面。此操作无法撤销。",
        DamagedCopiesSaveFirst = "将先保存当前会话，再删除以下副本：",
        DamagedCopiesUnverified = "无法验证部分损坏副本。不会删除任何副本；请刷新会话信息后重试。",
        KeepDamagedCopies = "保留副本",
        DeleteDamagedCopies = "删除列出的副本",
        EnableSavingToDeleteCopies = "请先启用会话保存，再删除损坏副本。"
    };
}
