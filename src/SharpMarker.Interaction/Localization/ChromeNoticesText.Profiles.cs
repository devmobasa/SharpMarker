namespace SharpMarker.Interaction.Localization;

public abstract partial class ChromeNoticesText
{
    public abstract string PrintProfile( bool exported );

    public abstract string HighContrastProfile( bool exported );
}

public sealed partial class EnglishChromeNoticesText
{
    private readonly string _printExported;

    private readonly string _printCanvas;

    public override string PrintProfile( bool exported ) => exported ? _printExported : _printCanvas;

    private readonly string _contrastExported;

    private readonly string _contrastCanvas;

    public override string HighContrastProfile( bool exported ) => exported ? _contrastExported : _contrastCanvas;
}
