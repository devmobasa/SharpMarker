namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSessionActionsText : SessionActionsText
{
    public SimplifiedChineseSessionActionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Unavailable = transform( "会话文件操作不可用" );
        FinishTheCurrentOperationFirst = transform( "请先完成当前操作" );
        SkipTourToClear = transform( "请关闭“会话”并选择“跳过导览”，然后再清除绘图。" );
        SessionNameEnterToConfirmEscapeToCancel = transform( "会话名称 · Enter 确认 · Escape 取消" );
        ValidNameHint = transform( "使用 1–64 个字符的名称，不含路径分隔符" );
        DamagedCopiesRetained = transform( "损坏副本可能仍保留私密页面和图像 · 查看" );
        ReviewDamagedCopies = transform( "查看损坏副本…" );
        DamagedCopiesWarning = transform( "删除这些副本可能会失去唯一可恢复的内容，包括此会话的其他页面。此操作无法撤销。" );
        DamagedCopiesSaveFirst = transform( "将先保存当前会话，再删除以下副本：" );
        DamagedCopiesUnverified = transform( "无法验证部分损坏副本。不会删除任何副本；请刷新会话信息后重试。" );
        KeepDamagedCopies = transform( "保留副本" );
        DeleteDamagedCopies = transform( "删除列出的副本" );
        EnableSavingToDeleteCopies = transform( "请先启用会话保存，再删除损坏副本。" );
    }

    public override string FinishTheCurrentOperationFirst { get; }

    public override string SkipTourToClear { get; }

    public override string SessionNameEnterToConfirmEscapeToCancel { get; }

    public override string ValidNameHint { get; }

    public override string DamagedCopiesRetained { get; }

    public override string ReviewDamagedCopies { get; }

    public override string DamagedCopiesWarning { get; }

    public override string DamagedCopiesSaveFirst { get; }

    public override string DamagedCopiesUnverified { get; }

    public override string KeepDamagedCopies { get; }

    public override string DeleteDamagedCopies { get; }

    public override string EnableSavingToDeleteCopies { get; }

}
