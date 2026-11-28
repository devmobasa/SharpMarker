namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseChromeNoticesText
{
    private readonly string _printExported;

    private readonly string _printCanvas;

    public override string PrintProfile( bool exported ) => exported ? _printExported : _printCanvas;

    private readonly string _contrastExported;

    private readonly string _contrastCanvas;

    public override string HighContrastProfile( bool exported ) => exported ? _contrastExported : _contrastCanvas;
}
