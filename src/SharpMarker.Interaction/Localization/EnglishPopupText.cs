using System.Collections.Frozen;
using SharpMarker.Config;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishPopupText : PopupText
{
    public override System.Collections.Immutable.ImmutableArray<(string Token, string Label)> LayoutSections { get; }

    public EnglishPopupText( Func<string, string>? transform = null ) : base( transform, StatusItemCaptions )
    {
        transform ??= static value => value;
        Chrome = new EnglishChromeMenuText( transform );
        _presetTitle = transform( "Preset {0}" );
        _presetEmpty = transform( "Preset {0} · empty" );
        _presetDescription = transform( "Preset {0}: {1}" );
        _presetTool = transform( "{0} · {1} · {2} px" );
        _emptyPresetHint = transform( "Preset {0} is empty — click or {1} saves the current tool here" );
        _presetHint = transform( "{0} · {1} applies · {2} saves · {3} clears" );
        FooterClose = transform( "↑↓ Choose · Enter · Esc Close" );
        FooterEscape = transform( "Esc Close" );
        FooterBack = transform( "↑↓ Choose · Enter · Esc Back" );
        CustomizeBack = transform( "‹ Customize toolbar" );
        _closePanel = transform( "Close the {0} panel first" );
        _onePage = transform( "{0} · {1} page" );
        _manyPages = transform( "{0} · {1} pages" );
        _moveEarlier = transform( "Move {0} earlier" );
        _moveLater = transform( "Move {0} later" );
        _alreadyFirst = transform( "{0} is already first" );
        _alreadyLast = transform( "{0} is already last" );
        _hideEverywhere = transform( "Hide {0} in every layout that has it" );
        _showEverywhere = transform( "Show {0} in every layout that has it" );
        _shownIn = transform( "{0} in {1}: shown" );
        _hiddenIn = transform( "{0} in {1}: hidden" );
        _turnOff = transform( "Turn {0} off in every layout" );
        _turnOn = transform( "Turn {0} on in every layout" );
        _onIn = transform( "{0} in {1}: on" );
        _offIn = transform( "{0} in {1}: off" );
        PreferencesTitle = transform( "Toolbar" );
        ShownInLabel = transform( "Shown in" );
        DragHint = transform( "Drag to reorder" );
        Layouts = new SharpMarker.Config.EnglishConfigurationChoicesText( transform ).ToolbarLayouts;
        Groups = new Dictionary<string, string>
        {
            [SharpMarker.Config.ToolbarCatalog.ToolsId] = transform( "Tools" ),
            [SharpMarker.Config.ToolbarCatalog.HistoryId] = transform( "History" ),
            [SharpMarker.Config.ToolbarCatalog.WindowId] = transform( "Window" )
        }.ToFrozenDictionary( );

        StepUndoRedo = transform( "Step undo/redo" );
        StepButtons = transform( "Step buttons" );
        DelaySlider = transform( "Delay slider" );
        Pace = transform( "Pace" );
        _increaseSteps = transform( "Increase {0} steps" );
        _decreaseSteps = transform( "Decrease {0} steps" );
        CloseMoreFirst = transform( "Close More first" );
        Restore = transform( "Restore" );
        ShowEveryItemInBuiltInOrder = transform( "Show every item in every layout, in its built-in order" );
        EveryItemShownInBuiltInOrder = transform( "Every item is shown in every layout, in its built-in order" );
        MoveEarlier = transform( "Move earlier" );
        MoveLater = transform( "Move later" );
        Shapes = transform( "Shapes" );
        More = transform( "More" );
        SaveSession = transform( "Save session" );
        RestoreSessionAtStart = transform( "Restore session at start" );
        Simple = transform( "Simple" );
        Regular = transform( "Regular" );
        Advanced = transform( "Advanced" );
        Presets = transform( "Presets" );
        QuickColors = transform( "Quick colours" );
        History = transform( "History" );
        Shortcuts = transform( "Shortcuts" );
        Icons = transform( "Icons" );
        PresetNotices = transform( "Preset notices" );
        CustomizeItems = transform( "Customize items…" );
        _hiddenItems = transform( "{0} hidden…" );
        StatusBar = transform( "Status bar…" );
        OverlayHeading = transform( "Overlay" );
        InputHUD = transform( "Input HUD" );
        ClickHighlights = transform( "Click highlights" );
        PinToolbar = transform( "Pin toolbar" );
        DimWhenIdle = transform( "Dim when idle" );
        RememberToolbar = transform( "Remember toolbar" );
        ShowAtStart = transform( "Show at start" );
        SaveCurrentToolHere = transform( "Save current tool here" );
        SaveThisStyle = transform( "Save this style" );
        Clear = transform( "Clear" );
        Overflow = transform( "Overflow" );
        Style = transform( "Style" );
        Layout = transform( "Layout" );
        Customize = transform( "Customize" );
        Palette = transform( "Palette" );
        Tools = transform( "Tools" );
        Canvas = transform( "Canvas" );
        Session = transform( "Session" );
        Settings = transform( "Settings" );
        StatusBarHeading = transform( "Status bar" );
        Interactive = transform( "Interactive" );
        ClicksPassThroughWhenOff = transform( "When off, left clicks pass through to the canvas. Right-click still opens these options." );
        TopLeft = transform( "Top left" );
        TopRight = transform( "Top right" );
        BottomLeft = transform( "Bottom left" );
        BottomRight = transform( "Bottom right" );
        TopCenter = transform( "Top centre" );
        BottomCenter = transform( "Bottom centre" );
        InputHudSettings = transform( "Input HUD settings…" );
        ClickHighlightSettings = transform( "Click highlight settings…" );
        HudPosition = transform( "Position" );
        Top = transform( "Top" );
        Bottom = transform( "Bottom" );
        Left = transform( "Left" );
        Center = transform( "Centre" );
        Right = transform( "Right" );
        LayoutSections =
        [
            (TokenNames.Presets, Presets), (TokenNames.Colors, QuickColors), (TokenNames.History, History), (TokenNames.Keys, Shortcuts),
            (TokenNames.Icons, Icons)
        ];
    }

    public override string CloseMoreFirst { get; }

    public override string Restore { get; }

    public override string ShowEveryItemInBuiltInOrder { get; }

    public override string EveryItemShownInBuiltInOrder { get; }

    public override string MoveEarlier { get; }

    public override string MoveLater { get; }

    public override string Shapes { get; }

    public override string More { get; }

    public override string SaveSession { get; }

    public override string RestoreSessionAtStart { get; }

    public override string Simple { get; }

    public override string Regular { get; }

    public override string Advanced { get; }

    public override string Presets { get; }

    public override string QuickColors { get; }

    public override string History { get; }

    public override string Shortcuts { get; }

    public override string Icons { get; }

    public override string PresetNotices { get; }

    public override string CustomizeItems { get; }

    public override string StatusBar { get; }

    public override string OverlayHeading { get; }

    public override string InputHUD { get; }

    public override string ClickHighlights { get; }

    public override string PinToolbar { get; }

    public override string DimWhenIdle { get; }

    public override string RememberToolbar { get; }

    public override string ShowAtStart { get; }

    public override string SaveCurrentToolHere { get; }

    public override string SaveThisStyle { get; }

    public override string Clear { get; }

    public override string Overflow { get; }

    public override string Style { get; }

    public override string Layout { get; }

    public override string Customize { get; }

    public override string Palette { get; }

    public override string Tools { get; }

    public override string Canvas { get; }

    public override string Session { get; }

    public override string Settings { get; }

    public override string StatusBarHeading { get; }

    public override string Interactive { get; }

    public override string ClicksPassThroughWhenOff { get; }

    public override string TopLeft { get; }

    public override string TopRight { get; }

    public override string BottomLeft { get; }

    public override string BottomRight { get; }
}
