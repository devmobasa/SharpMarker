using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The control registry: a lookup from a setting's section and key to the factory of its control, for settings whose value has a
/// shape of its own. A setting without an entry gets the control its type suggests, as <see cref="Field"/> builds it.
/// </summary>
public sealed partial class EditorWindow
{
    private readonly List<Action<ImmutableArray<SettingsIssue>>> _issueViews = [];

    private Dictionary<(string Section, string Key), Func<FieldContext, FieldParts>>? _registry;

    /// <summary>The dialog the Browse… buttons open; a test replaces it.</summary>
    internal IFolderPicker FolderPicker { get; set; } = new StorageFolderPicker( );

    private Dictionary<(string Section, string Key), Func<FieldContext, FieldParts>> Registry => _registry ??= new( )
    {
        [(ToggleShortcut.Section, ToggleShortcut.Key)] = ToggleShortcutField,
        [(UiLanguageNames.Section, UiLanguageNames.Language)] = LanguageField,
        [(UiLanguageNames.Section, LocalNames.UiTheme)] = ThemeField,
        [(UiLanguageNames.Section, UiAccentNames.Key)] = AccentField,
        [(DragSettingNames.Drawing, DragSettingNames.DragTools)] = context =>
            DragToolsField.Create( context, _text, _quiet, ( ) => _session.Document.Config.Drawing.DragTools, EditDragTools ),
        [(LocalNames.Drawing, LocalNames.FontFamily)] = FontFamilyField,
        [(LocalNames.Drawing, LocalNames.FontCycle)] = FontCycleField,
        [(LocalNames.Capture, LocalNames.ScreenshotDirectory)] = PathSetting,
        [(LocalNames.Capture, LocalNames.FilenameTemplate)] = CaptureTemplate,
        [(LocalNames.Capture, LocalNames.PdfFilenameTemplate)] = CaptureTemplate,
        [(SettingNames.Session, LocalNames.Path)] = PathSetting,
        [(SettingNames.Session, SessionLimitNames.MaxPersistedUndoDepth)] = context =>
            PersistedUndoDepthField.Create( context, _text, _formatCulture, ( ) => _session.Document.Config.Drawing.UndoLimit ),
        [(LocalNames.Drawing, LocalNames.SmoothingPasses)] = context => SliderFields.Stops( context, _text.Editor.Smoothing ),
        [(LocalNames.Drawing, LocalNames.RecognitionSensitivity)] = context => SliderFields.Stops( context, _text.Editor.Recognition ),
        [(LocalNames.Toolbar, LocalNames.PositionX)] = context => SliderFields.PercentPosition( context, _text ),
        [(LocalNames.Toolbar, LocalNames.PositionY)] = context => PositionFields.VerticalPosition( context, _text, Draft, MoveToolbar ),
        [(TokenNames.Overlay, LocalNames.PaletteScale)] = context => SliderFields.PaletteSize( context, _text ),
        [(TokenNames.Overlay, LocalNames.PaletteRows)] = context => SliderFields.PaletteRowCount( context, _text ),
        [(TokenNames.Overlay, LocalNames.FloatingBadgePosition)] = context => Place( context, ScreenChrome.FloatingBadge, PickerPlaces.Corners ),
        [(TokenNames.Overlay, LocalNames.TimerPosition)] = context => Place( context, ScreenChrome.FloatingBadge, PickerPlaces.Corners ),
        [(ConfiguratorSections.InputHud, LocalNames.Position)] = context => Place( context, ScreenChrome.InputHud, PickerPlaces.Edges ),
        [(LocalNames.Toolbar, LocalNames.HiddenItems)] = _ => Toolbar.VisibleItems( ),
        [(LocalNames.Toolbar, LocalNames.ItemOrder)] = _ => Toolbar.ToolOrder( ),
        [(TokenNames.Overlay, SpotlightSettingNames.Magnification)] = context => SliderFields.SpotlightNumber( context, _text ),
        [(TokenNames.Overlay, SpotlightSettingNames.DimOpacity)] = context => SliderFields.SpotlightNumber( context, _text ),
        [(TokenNames.Overlay, SpotlightSettingNames.Feather)] = context => SliderFields.SpotlightNumber( context, _text )
    };

    /// <summary>The control a setting gets: its registered factory's, else the one its type suggests.</summary>
    private FieldParts Create( FieldContext context )
    {
        if ( _platform.WindowsPreview && context.Section == ConfiguratorSections.Overlay && context.Key == SettingsCatalogNames.PreferredOutputKey )
        {
            return WindowsPreferredOutputField.Create( context, _text.Editor, _monitors );
        }

        if ( ColourFields.IsColourSetting( context ) )
        {
            return ColourFields.Colour( context, _text );
        }

        if ( SettingsCatalog.IsHelpSetting( context.Section, context.Key ) )
        {
            return ChromeStyleFields.Help( context, _text );
        }

        if ( SettingsCatalog.IsStatusSetting( context.Section, context.Key ) || SettingsCatalog.IsZoomSetting( context.Section, context.Key ) )
        {
            return StatusBarSetting( context );
        }

        if ( Registry.TryGetValue( (context.Section, context.Key), out var factory ) )
        {
            return factory( context );
        }

        var control = Field( context.Section, context.Key, context.Value, context.Type, context.Unit );
        if ( control is ComboBox combo && UsesSegments( context ) && combo.ItemCount is 2 or 3 )
        {
            return new FieldParts( new SegmentedChoice( combo, context.Name, context.Key, _text.Choices ), combo );
        }

        return new FieldParts( control, control );
    }

    private static bool UsesSegments( FieldContext context ) => (context.Section, context.Key) is
        (SettingsCatalogNames.Overlay, LocalNames.DefaultMode ) or
        (SettingsCatalogNames.Pdf, LocalNames.Orientation ) or
        (SettingsCatalogNames.Toolbar, LocalNames.Display );

    private FieldParts FontFamilyField( FieldContext context ) => FontFields.Family( context, _text, _issueViews.Add, RefreshStatus );

    private FieldParts FontCycleField( FieldContext context ) => FontFields.Cycle( context, _text, _issueViews.Add, RefreshStatus );

    /// <summary>A capture filename template, with the file it would save as from the draft's folder and format.</summary>
    private FieldParts CaptureTemplate( FieldContext context ) =>
        CaptureTemplateField.Create( context, _text, ( ) => _session.Document.Config.Capture, _platform.WindowsPreview );

    private FieldParts PathSetting( FieldContext context ) =>
        PathField.Create( context, _text, ( ) => FolderPicker, _session.Document.WritePath,
            windowsSession: _platform.WindowsPreview && context.Section == SettingNames.Session );

    /// <summary>A place setting drawn as a miniature screen, which draws the other chrome from the draft.</summary>
    private FieldParts Place( FieldContext context, ScreenChrome subject, ImmutableArray<PickerPlace> places ) =>
        PositionFields.Place( context, subject, places, _text, Draft );

    /// <summary>The configuration the draft holds now, which the place pickers and the toolbar preview draw.</summary>
    private AppConfig Draft( ) => _session.Document.Config;

    /// <summary>Writes the drag tools mapping that one drag choice edited, as one setting.</summary>
    private void EditDragTools( JsonNode? data ) => Edit( DragSettingNames.Drawing, DragSettingNames.DragTools, data );
}

file static class LocalNames
{
    internal const string UiTheme = "theme";

    internal const string DefaultMode = "defaultMode";

    internal const string Orientation = "orientation";

    internal const string Display = "display";

    internal const string FilenameTemplate = "filenameTemplate";

    internal const string PdfFilenameTemplate = "pdfFilenameTemplate";

    internal const string Capture = "capture";

    internal const string Drawing = "drawing";

    internal const string FontCycle = "fontCycle";

    internal const string FontFamily = "fontFamily";

    internal const string FloatingBadgePosition = "floatingBadgePosition";

    internal const string TimerPosition = "timerPosition";

    internal const string HiddenItems = "hiddenItems";

    internal const string ItemOrder = "itemOrder";

    internal const string Path = "path";

    internal const string Position = "position";

    internal const string PositionX = "positionX";

    internal const string PositionY = "positionY";

    internal const string PaletteScale = "paletteScale";

    internal const string PaletteRows = "paletteRows";

    internal const string RecognitionSensitivity = "recognitionSensitivity";

    internal const string ScreenshotDirectory = "screenshotDirectory";

    internal const string SmoothingPasses = "smoothingPasses";

    internal const string Toolbar = "toolbar";
}
