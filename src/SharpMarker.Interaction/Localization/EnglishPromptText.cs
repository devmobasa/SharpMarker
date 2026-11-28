namespace SharpMarker.Interaction.Localization;

public sealed class EnglishPromptText : PromptText
{
    public EnglishPromptText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ANameNeedsAtLeastOneCharacter = transform( "A name needs at least one character" );
        NameLengthLimit = transform( "Names must have 1–64 characters" );
        ValidNameHint = transform( "Use a name of 1–64 characters without path separators" );
    }

    public override string ANameNeedsAtLeastOneCharacter { get; }

    public override string NameLengthLimit { get; }

    public override string ValidNameHint { get; }
}
