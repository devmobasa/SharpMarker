using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

/// <summary>Toolbar popups: menu entries, layout choices and footers.</summary>
public sealed partial class PopupText
{
    public required ImmutableArray<(string Token, string Label)> LayoutSections { get; init; }

    public required string CloseMoreFirst { get; init; }

    public required string Restore { get; init; }

    public required string ShowEveryItemInBuiltInOrder { get; init; }

    public required string EveryItemShownInBuiltInOrder { get; init; }

    public required string MoveEarlier { get; init; }

    public required string MoveLater { get; init; }

    public required string Shapes { get; init; }

    public required string More { get; init; }

    public required string SaveSession { get; init; }

    public required string RestoreSessionAtStart { get; init; }

    public required string Simple { get; init; }

    public required string Regular { get; init; }

    public required string Advanced { get; init; }

    public required string Presets { get; init; }

    public required string QuickColors { get; init; }

    public required string History { get; init; }

    public required string Shortcuts { get; init; }

    public required string Icons { get; init; }

    public required string PresetNotices { get; init; }

    public required string CustomizeItems { get; init; }

    public required string StatusBar { get; init; }

    public required string OverlayHeading { get; init; }

    public required string InputHUD { get; init; }

    public required string ClickHighlights { get; init; }

    public required string PinToolbar { get; init; }

    public required string DimWhenIdle { get; init; }

    public required string RememberToolbar { get; init; }

    public required string ShowAtStart { get; init; }

    public required string SaveCurrentToolHere { get; init; }

    /// <summary>The toolbar's one preset button while no slot holds anything.</summary>
    public required string SaveThisStyle { get; init; }

    public required string Clear { get; init; }

    public required string Overflow { get; init; }

    public required string Style { get; init; }

    public required string Layout { get; init; }

    public required string Customize { get; init; }

    public required string Palette { get; init; }

    public required string Tools { get; init; }

    public required string Canvas { get; init; }

    public required string Session { get; init; }

    public required string Settings { get; init; }

    public required string StatusBarHeading { get; init; }

    public required string Interactive { get; init; }

    public required string ClicksPassThroughWhenOff { get; init; }

    public required string TopLeft { get; init; }

    public required string TopRight { get; init; }

    public required string BottomLeft { get; init; }

    public required string BottomRight { get; init; }

    // ChromeMenus
    public required ChromeMenuText Chrome { get; init; }

    // Details
    public required string FooterClose { get; init; }

    public required string FooterEscape { get; init; }

    public required string FooterBack { get; init; }

    public required string CustomizeBack { get; init; }

    public required string PreferencesTitle { get; init; }

    public required string ShownInLabel { get; init; }

    public required string DragHint { get; init; }

    public required IReadOnlyDictionary<ToolbarLayout, string> Layouts { get; init; }

    public required IReadOnlyDictionary<string, string> Groups { get; init; }

    public required string ClosePanelFormat { get; init; }

    public required string HiddenItemsFormat { get; init; }

    public required string OnePageFormat { get; init; }

    public required string ManyPagesFormat { get; init; }

    public required string MoveEarlierFormat { get; init; }

    public required string MoveLaterFormat { get; init; }

    public required string AlreadyFirstFormat { get; init; }

    public required string AlreadyLastFormat { get; init; }

    public required string HideEverywhereFormat { get; init; }

    public required string ShowEverywhereFormat { get; init; }

    public required string ShownInFormat { get; init; }

    public required string HiddenInFormat { get; init; }

    public required string TurnOffFormat { get; init; }

    public required string TurnOnFormat { get; init; }

    public required string OnInFormat { get; init; }

    public required string OffInFormat { get; init; }

    // InputHud
    public required string InputHudSettings { get; init; }

    public required string ClickHighlightSettings { get; init; }

    public required string HudPosition { get; init; }

    public required string Top { get; init; }

    public required string Bottom { get; init; }

    public required string Left { get; init; }

    public required string Center { get; init; }

    public required string Right { get; init; }

    public required string TopCenter { get; init; }

    public required string BottomCenter { get; init; }

    // Readouts
    public required string PresetTitleFormat { get; init; }

    public required string PresetEmptyFormat { get; init; }

    public required string PresetDescriptionFormat { get; init; }

    public required string PresetToolFormat { get; init; }

    public required string EmptyPresetHintFormat { get; init; }

    public required string PresetHintFormat { get; init; }

    // StatusItems
    public required IReadOnlyDictionary<StatusBarItem, string> StatusItems { get; init; }

    // Steps
    public required string StepUndoRedo { get; init; }

    public required string StepButtons { get; init; }

    public required string DelaySlider { get; init; }

    public required string Pace { get; init; }

    public required string IncreaseStepsFormat { get; init; }

    public required string DecreaseStepsFormat { get; init; }

    public string ClosePanel( string caption ) =>
        string.Format( CultureInfo.InvariantCulture, ClosePanelFormat, caption );

    public string HiddenItems( int count ) =>
        string.Format( CultureInfo.InvariantCulture, HiddenItemsFormat, count );

    public string PageCount( string name, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OnePageFormat : ManyPagesFormat, name, count );

    public string MoveHint( string label, bool earlier, bool possible )
    {
        var template = earlier ? AlreadyFirstFormat : AlreadyLastFormat;
        if ( possible )
        {
            template = earlier ? MoveEarlierFormat : MoveLaterFormat;
        }

        return string.Format( CultureInfo.InvariantCulture, template, label );
    }

    public string ToggleEverywhere( string label, bool shown ) =>
        string.Format( CultureInfo.InvariantCulture, shown ? HideEverywhereFormat : ShowEverywhereFormat, label );

    public string LayoutItem( string label, string layout, bool shown ) =>
        string.Format( CultureInfo.InvariantCulture, shown ? ShownInFormat : HiddenInFormat, label, layout );

    public string ToggleSetting( string label, bool on ) =>
        string.Format( CultureInfo.InvariantCulture, on ? TurnOffFormat : TurnOnFormat, label );

    public string LayoutSetting( string label, string layout, bool on ) =>
        string.Format( CultureInfo.InvariantCulture, on ? OnInFormat : OffInFormat, label, layout );

    /// <summary>A place for the input HUD, named in full, as in "Bottom centre".</summary>
    public string HudPlace( InputHudPosition position ) => position switch
    {
        InputHudPosition.TopLeft => TopLeft,
        InputHudPosition.TopCenter => TopCenter,
        InputHudPosition.TopRight => TopRight,
        InputHudPosition.BottomLeft => BottomLeft,
        InputHudPosition.BottomRight => BottomRight,
        _ => BottomCenter
    };

    public string PresetTitle( int number ) =>
        string.Format( CultureInfo.InvariantCulture, PresetTitleFormat, number );

    public string PresetEmpty( int number ) =>
        string.Format( CultureInfo.InvariantCulture, PresetEmptyFormat, number );

    public string PresetDescription( int number, string description ) =>
        string.Format( CultureInfo.InvariantCulture, PresetDescriptionFormat, number, description );

    public string PresetTool( string tool, string color, string size ) =>
        string.Format( CultureInfo.InvariantCulture, PresetToolFormat, tool, color, size );

    public string EmptyPresetHint( int number, string save ) =>
        string.Format( CultureInfo.InvariantCulture, EmptyPresetHintFormat, number, save );

    public string PresetHint( string description, string apply, string save, string clear ) =>
        string.Format( CultureInfo.InvariantCulture, PresetHintFormat, description, apply, save, clear );

    public string AdjustSteps( string command, bool increase ) =>
        string.Format( CultureInfo.InvariantCulture, increase ? IncreaseStepsFormat : DecreaseStepsFormat, command );
}
