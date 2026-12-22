namespace SharpMarker.Interaction.Localization;

/// <summary>The name prompt's labels and validation messages.</summary>
public abstract class PromptText
{
    public abstract string ANameNeedsAtLeastOneCharacter { get; }

    public abstract string NameLengthLimit { get; }

    public abstract string ValidNameHint { get; }

    public abstract string PageNameLabel { get; }

    public abstract string BoardNameLabel { get; }

    public abstract string PresetNameLabel { get; }

    public abstract string PaletteNameLabel { get; }

    public abstract string SessionNameLabel { get; }

    public abstract string TimerMinutesLabel { get; }
}
