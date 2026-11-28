namespace SharpMarker.Interaction.Localization;

public abstract partial class CanvasText
{
    public abstract string CropHint { get; }

    public abstract string InvalidPolygon { get; }
}

public sealed partial class EnglishCanvasText
{
    public override string CropHint { get; }

    public override string InvalidPolygon { get; }
}
