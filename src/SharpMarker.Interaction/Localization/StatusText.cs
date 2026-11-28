namespace SharpMarker.Interaction.Localization;

/// <summary>The status bar's segments and tooltips.</summary>
public abstract partial class StatusText
{
    public abstract string StickyNote { get; }

    public abstract string ColorClickToPickAnother { get; }

    public abstract string ToolClickToChooseAnother { get; }

    public abstract string SpotlightMagnificationScrollOrToolbar { get; }

    public abstract string TextSizeClickToAdjust { get; }

    public abstract string StrengthClickToAdjust { get; }

    public abstract string SizeClickToAdjust { get; }

    public abstract string CurrentMonitorClickForNext { get; }

    public abstract string ClickHighlights { get; }

    public abstract string ClickHighlightsClickToTurnOff { get; }

    public abstract string ShowTheToolbarAgain { get; }

    public abstract string AboutSharpMarker { get; }

    public abstract string BoardClickToChangeIt { get; }

    public abstract string PagesClickToSwitchOrAddOne { get; }

    public abstract string Image { get; }

    public abstract string Moved { get; }

    public abstract string BoardMovedClickToPutBack { get; }

    public abstract string CustomColourProfileClickForNormalColours { get; }

    public abstract string PrintColours { get; }

    public abstract string PrintProfileSelectedClickForNormalColours { get; }

    public abstract string HighContrast { get; }

    public abstract string HighContrastSelectedClickForNormalColours { get; }
}
