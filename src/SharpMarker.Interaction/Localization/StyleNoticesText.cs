namespace SharpMarker.Interaction.Localization;

/// <summary>Notices from style commands and their choice captions.</summary>
public abstract partial class StyleNoticesText
{
    public abstract string RestartArrowLabels { get; }

    public abstract string Standard { get; }

    public abstract string Pointy { get; }

    public abstract string Curved { get; }

    public abstract string End { get; }

    public abstract string Start { get; }

    public abstract string Both { get; }

    public abstract string RestartCalloutNumbers { get; }

    public abstract string Style { get; }

    public abstract string LastPropertyEditDoesNotApply { get; }

    public abstract string Font { get; }

    public abstract string Fonts { get; }

    public abstract string ChooseAFontFamilyFirst { get; }

    /// <summary>A value command, such as Set drawing color, was run without a value it can read.</summary>
    public abstract string ChooseAValueFirst { get; }

    public abstract string FontCatalogueIsLoadingTryAgainShortly { get; }

    public abstract string NoFontsConfiguredToCycleThrough { get; }

    public abstract string NoInstalledCycleFonts { get; }

    public abstract string SelectADrawingFirst { get; }

    public abstract string PresetChangedForThisRun { get; }

    public abstract string FillOn { get; }

    public abstract string FillOff { get; }

    public abstract string FillDoesNotApply { get; }
}
