namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishStatusText : StatusText
{
    public EnglishStatusText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        HelpTooltip = transform( "Every shortcut and command" );
        SearchEveryCommand = transform( "Search every command" );
        _page = transform( "Page {0}/{1}" );
        _pixels = transform( "{0:0} px" );
        _strength = transform( "Strength {0:0}" );
        _magnification = transform( "{0:0.##}×" );
        _freezeMagnification = transform( "{0:0.##}× (freeze to preview)" );
        _selectionSize = transform( "{0:0}×{1:0} px" );
        _selectionItems = transform( "{0} items: {1}" );
        StickyNote = transform( "Sticky note" );
        ColorClickToPickAnother = transform( "Colour: click to choose another" );
        ToolClickToChooseAnother = transform( "Tool: click to choose another" );
        SpotlightMagnificationScrollOrToolbar = transform( "Spotlight magnification: scroll on the canvas or adjust in the toolbar" );
        TextSizeClickToAdjust = transform( "Text size: click to adjust" );
        StrengthClickToAdjust = transform( "Strength: click to adjust" );
        SizeClickToAdjust = transform( "Size: click to adjust" );
        CurrentMonitorClickForNext = transform( "Current monitor: click to move to the next" );
        ClickHighlights = transform( "Click highlights" );
        ClickHighlightsClickToTurnOff = transform( "Click highlights: click to turn off" );
        ShowTheToolbarAgain = transform( "Show the toolbar again" );
        AboutSharpMarker = transform( "About Wayscriber" );
        BoardClickToChangeIt = transform( "Board: click to change it" );
        PagesClickToSwitchOrAddOne = transform( "Pages: click to switch or add one" );
        Image = transform( "Image" );
        Moved = transform( "Moved" );
        BoardMovedClickToPutBack = transform( "Board moved with Space+drag: click to put it back" );
        CustomColourProfileClickForNormalColours = transform( "Custom colour profile: click for normal colours" );
        PrintColours = transform( "Print colours" );
        PrintProfileSelectedClickForNormalColours = transform( "Print profile selected: click for normal colours" );
        HighContrast = transform( "High contrast" );
        HighContrastSelectedClickForNormalColours = transform( "High contrast selected: click for normal colours" );
    }

    public override string StickyNote { get; }

    public override string ColorClickToPickAnother { get; }

    public override string ToolClickToChooseAnother { get; }

    public override string SpotlightMagnificationScrollOrToolbar { get; }

    public override string TextSizeClickToAdjust { get; }

    public override string StrengthClickToAdjust { get; }

    public override string SizeClickToAdjust { get; }

    public override string CurrentMonitorClickForNext { get; }

    public override string ClickHighlights { get; }

    public override string ClickHighlightsClickToTurnOff { get; }

    public override string ShowTheToolbarAgain { get; }

    public override string AboutSharpMarker { get; }

    public override string BoardClickToChangeIt { get; }

    public override string PagesClickToSwitchOrAddOne { get; }

    public override string Image { get; }

    public override string Moved { get; }

    public override string BoardMovedClickToPutBack { get; }

    public override string CustomColourProfileClickForNormalColours { get; }

    public override string PrintColours { get; }

    public override string PrintProfileSelectedClickForNormalColours { get; }

    public override string HighContrast { get; }

    public override string HighContrastSelectedClickForNormalColours { get; }
}
