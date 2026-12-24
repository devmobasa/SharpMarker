namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>A dark pill with a label, at an opacity so it can fade: the shape and text recognition chips and the input HUD's chips.</summary>
public sealed record ChipVisual( string Label, float Opacity )
{
    private const float DefaultChipFontSize = 13;

    public float FontSize { get; init; } = DefaultChipFontSize;
}
