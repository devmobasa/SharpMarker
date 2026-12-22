namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePromptText : PromptText
{
    public SimplifiedChinesePromptText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ANameNeedsAtLeastOneCharacter = transform( "名称至少需要 1 个字符" );
        NameLengthLimit = transform( "名称须为 1–64 个字符" );
        ValidNameHint = transform( "使用 1–64 个字符的名称，不含路径分隔符" );
        PageNameLabel = transform( "页面名称" );
        BoardNameLabel = transform( "画板名称" );
        PresetNameLabel = transform( "预设名称" );
        PaletteNameLabel = transform( "调色板名称" );
        SessionNameLabel = transform( "会话名称" );
        TimerMinutesLabel = transform( "计时器分钟数，1 到 600" );
    }

    public override string ANameNeedsAtLeastOneCharacter { get; }

    public override string NameLengthLimit { get; }

    public override string ValidNameHint { get; }

    public override string PageNameLabel { get; }

    public override string BoardNameLabel { get; }

    public override string PresetNameLabel { get; }

    public override string PaletteNameLabel { get; }

    public override string SessionNameLabel { get; }

    public override string TimerMinutesLabel { get; }
}
