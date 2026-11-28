namespace SharpMarker.Interaction.Localization;

public abstract partial class AppNoticesText
{
    public abstract string DebugInfoCollecting { get; }

    public abstract string DebugInfoAlreadyCollecting { get; }

    public abstract string DebugInfoCopied { get; }

    public abstract string DebugInfoNotCopied { get; }
}

public sealed partial class EnglishAppNoticesText : AppNoticesText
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
        _debugInfoCollecting = transform( "Collecting debug info…" );
        _debugInfoAlreadyCollecting = transform( "Already collecting debug info" );
        _debugInfoCopied = transform( "Debug info copied · paste it into a bug report" );
        _debugInfoNotCopied = transform( "Debug info could not be copied to the clipboard" );
    }
}
