namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChinesePromptText : PromptText
{
    public SimplifiedChinesePromptText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ANameNeedsAtLeastOneCharacter = transform( "名称至少需要 1 个字符" );
        NameLengthLimit = transform( "名称须为 1–64 个字符" );
        ValidNameHint = transform( "使用 1–64 个字符的名称，不含路径分隔符" );
    }

    public override string ANameNeedsAtLeastOneCharacter { get; }

    public override string NameLengthLimit { get; }

    public override string ValidNameHint { get; }
}
