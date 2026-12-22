namespace SharpMarker.Interaction.Localization;

public sealed class EnglishPromptText : PromptText
{
    public EnglishPromptText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ANameNeedsAtLeastOneCharacter = transform( "A name needs at least one character" );
        NameLengthLimit = transform( "Names must have 1–64 characters" );
        ValidNameHint = transform( "Use a name of 1–64 characters without path separators" );
        PageNameLabel = transform( "Page name" );
        BoardNameLabel = transform( "Board name" );
        PresetNameLabel = transform( "Preset name" );
        PaletteNameLabel = transform( "Palette name" );
        SessionNameLabel = transform( "Session name" );
        TimerMinutesLabel = transform( "Timer minutes, 1 to 600" );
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
