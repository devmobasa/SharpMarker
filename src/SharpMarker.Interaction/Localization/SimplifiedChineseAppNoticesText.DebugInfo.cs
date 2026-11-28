namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseAppNoticesText : AppNoticesText
{
    public override string DebugInfoCollecting => _debugInfoCollecting;

    public override string DebugInfoAlreadyCollecting => _debugInfoAlreadyCollecting;

    public override string DebugInfoCopied => _debugInfoCopied;

    public override string DebugInfoNotCopied => _debugInfoNotCopied;

    private string _debugInfoCollecting = "";

    private string _debugInfoAlreadyCollecting = "";

    private string _debugInfoCopied = "";

    private string _debugInfoNotCopied = "";

    private void InitializeDebugInfo( Func<string, string> transform )
    {
        _debugInfoCollecting = transform( "正在收集调试信息…" );
        _debugInfoAlreadyCollecting = transform( "已在收集调试信息" );
        _debugInfoCopied = transform( "调试信息已复制 · 可用于排查问题" );
        _debugInfoNotCopied = transform( "无法将调试信息复制到剪贴板" );
    }
}
