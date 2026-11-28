namespace SharpMarker.Interaction.Localization;

/// <summary>The name prompt's hints and validation messages.</summary>
public abstract class PromptText
{
    public abstract string ANameNeedsAtLeastOneCharacter { get; }

    public abstract string NameLengthLimit { get; }

    public abstract string ValidNameHint { get; }
}
