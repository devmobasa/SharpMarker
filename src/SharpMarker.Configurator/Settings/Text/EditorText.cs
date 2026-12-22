using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string Unsaved { get; }

    public abstract string Saved { get; }

    public abstract string StylesConflict { get; }

    public abstract string StylesBroken { get; }

    public abstract string StylesLabel { get; }

    public abstract string AddFont { get; }

    public abstract string EmptyFontCycle { get; }

    public abstract string DefaultSessionFile { get; }

    public abstract string About { get; }

    public abstract string ResetAll { get; }

    public abstract string ResetAllHelp { get; }

    public abstract string ResetPage { get; }

    public string SearchPlaceholder( string shortcut ) => string.Format( CultureInfo.InvariantCulture, SearchPlaceholderFormat, shortcut );

    protected abstract string SearchPlaceholderFormat { get; }

    public abstract string WindowTitle { get; }

    public abstract string AutosaveNote { get; }

    public abstract string FollowRuntimeUndoLimit { get; }

    public abstract string ContinueEditing { get; }

    public abstract string DiscardAndClose { get; }

    public abstract string SaveAndClose { get; }

    public abstract string Settings { get; }

    public abstract string SettingsSections { get; }

    public abstract string ReloadHelp { get; }

    public abstract string CopyPath { get; }

    public abstract string Search { get; }

    public abstract string Save { get; }

    public abstract string SaveAndApply { get; }

    public abstract string SavedFile( string file );

    internal string PartialSave( string file, IEnumerable<string> details, string? validation )
    {
        var lines = details.Append( SavedFile( file ) );

        // The problems are listed right below, so the line that introduces them comes last.
        return string.Join( '\n', validation is null ? lines : lines.Append( validation ) );
    }

    internal string SaveStateCaption( bool loading, bool dirty )
    {
        if ( loading )
        {
            return Loading;
        }

        return dirty ? Unsaved : Saved;
    }

    public abstract string Discard { get; }

    public abstract string Reload { get; }

    public abstract string ReplaceBroken { get; }

    public abstract string DiscardAndReload { get; }

    public abstract string Overwrite { get; }

    public abstract string Loading { get; }

    public abstract string CloseQuestion { get; }

    public abstract string ConfigConflict { get; }

    public abstract string ConfigBroken { get; }

    public abstract string FontCatalogUnavailable { get; }

    public abstract string ReadFailure { get; }

    public abstract string FixToSave { get; }

    public abstract string ShowProblem { get; }

    public abstract string UnexpectedFailure { get; }

    public abstract string DraftOffer { get; }

    public abstract string Restore { get; }

    public abstract string RestoreBlocked { get; }

    public abstract string DragPerButton { get; }

    public abstract string DefaultDrags { get; }

    public abstract string DragColorPlaceholder { get; }

    public abstract string DragHelp { get; }

    public abstract string DragColorProblem { get; }

    public abstract string FocusedOutput { get; }

}

public sealed partial class EnglishEditorText : EditorText
{
    private readonly string _savedFile;

    public EnglishEditorText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        FollowRuntimeUndoLimit = transform( "Use runtime undo limit" );
        InitializeChanges( transform );
        Unsaved = transform( "Unsaved changes" );
        Saved = transform( "All changes saved" );
        StylesConflict = transform( "Presets & colours changed on disk after they were loaded." );
        StylesBroken = transform( "The Presets & colours file cannot be read. Replacing it discards what it holds." );
        StylesLabel = transform( "Presets & colours" );
        AddFont = transform( "Add" );
        EmptyFontCycle = transform( "Empty disables cycling." );
        DefaultSessionFile = transform( "Default session file" );
        About = transform( "About Wayscriber" );
        ResetAll = transform( "Reset to defaults" );
        ResetAllHelp = transform( "Set every setting to its default. Nothing changes on disk until you save." );
        ResetPage = transform( "Reset this page" );
        SearchPlaceholderFormat = transform( "Search settings ({0})" );
        WindowTitle = transform( "Wayscriber · Settings" );
        AutosaveNote = transform( "Autosave 0 disables automatic saves. Otherwise, save once editing pauses for Autosave idle or unsaved work reaches the " +
                                  "Autosave age, whichever comes first." );
        ContinueEditing = transform( "Continue editing" );
        DiscardAndClose = transform( "Discard and close" );
        SaveAndClose = transform( "Save and close" );
        Settings = transform( "Settings" );
        SettingsSections = transform( "Settings sections" );
        ReloadHelp = transform( "Read the settings file again" );
        CopyPath = transform( "Copy path" );
        Search = transform( "Search settings" );
        Save = transform( "Save" );
        SaveAndApply = transform( "Save & Apply All Changes" );
        _savedFile = transform( "Saved {0}." );
        Discard = transform( "Discard" );
        Reload = transform( "Reload" );
        ReplaceBroken = transform( "Replace the broken file" );
        DiscardAndReload = transform( "Discard my edits and reload" );
        Overwrite = transform( "Replace the file with my version" );
        Loading = transform( "Loading…" );
        CloseQuestion = transform( "Save before closing?" );
        ConfigConflict = transform( "The settings file changed on disk after it was loaded." );
        ConfigBroken = transform( "The settings file cannot be read. Replacing it discards what it holds." );
        FontCatalogUnavailable = transform( "Installed fonts could not be loaded; generic fallbacks remain available" );
        ReadFailure = transform( "Could not read the settings files again." );
        FixToSave = transform( "Fix to save" );
        ShowProblem = transform( "Show" );
        UnexpectedFailure = transform( "Something went wrong. Save your changes, then open Settings again." );
        DraftOffer = transform( "Settings closed with unsaved changes last time. Restore them?" );
        Restore = transform( "Restore" );
        RestoreBlocked = transform( "Save or discard your current changes first." );
        DragPerButton = transform( "Tool and colour for each button" );
        DefaultDrags = transform( "Inherit on left; menus and pan on right and middle" );
        DragColorPlaceholder = transform( "Current colour, name or #RRGGBB" );
        DragHelp = transform( "Tool and optional gesture colour" );
        DragColorProblem = transform( "Use a named drawing colour or #RGB, #RRGGBB or #RRGGBBAA." );
        FocusedOutput = transform( "Focused output" );
        Smoothing = Array.AsReadOnly( SmoothingCaptions.Select( transform ).ToArray( ) );
        Recognition = Array.AsReadOnly( RecognitionCaptions.Select( transform ).ToArray( ) );
        Drags = DragCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        _addFontLabel = transform( "{0} to add" );
        _copyFailure = transform( "Could not copy the path: {0}" );
        _saveFailure = transform( "Save failed: {0}" );
        _discardQuestion = transform( "Discard {0} unsaved changes?" );
        _fontUnavailable = transform( "Font unavailable · {0}" );
        _oneConflict = transform( "{0} keybinding conflict · see Keybindings" );
        _manyConflicts = transform( "{0} keybinding conflicts · see Keybindings" );
        _documentNote = transform( "{0} · {1}" );
        _percent = transform( "{0:0.#} %" );
        _pixels = transform( "{0} px" );
        _adjacentUnit = transform( "{0:0.##}{1}" );
        _buttonHeading = transform( "{0} button" );
        _dragToolLabel = transform( "{0} {1} tool" );
        _dragColorLabel = transform( "{0} {1} colour" );
    }

    public override string Unsaved { get; }

    public override string Saved { get; }

    public override string StylesConflict { get; }

    public override string StylesBroken { get; }

    public override string StylesLabel { get; }

    public override string AddFont { get; }

    public override string EmptyFontCycle { get; }

    public override string DefaultSessionFile { get; }

    public override string About { get; }

    public override string ResetAll { get; }

    public override string ResetAllHelp { get; }

    public override string ResetPage { get; }

    protected override string SearchPlaceholderFormat { get; }

    public override string WindowTitle { get; }

    public override string AutosaveNote { get; }

    public override string FollowRuntimeUndoLimit { get; }

    public override string ContinueEditing { get; }

    public override string DiscardAndClose { get; }

    public override string SaveAndClose { get; }

    public override string Settings { get; }

    public override string SettingsSections { get; }

    public override string ReloadHelp { get; }

    public override string CopyPath { get; }

    public override string Search { get; }

    public override string Save { get; }

    public override string SaveAndApply { get; }

    public override string SavedFile( string file ) => string.Format( CultureInfo.InvariantCulture, _savedFile, file );

    public override string Discard { get; }

    public override string Reload { get; }

    public override string ReplaceBroken { get; }

    public override string DiscardAndReload { get; }

    public override string Overwrite { get; }

    public override string Loading { get; }

    public override string CloseQuestion { get; }

    public override string ConfigConflict { get; }

    public override string ConfigBroken { get; }

    public override string FontCatalogUnavailable { get; }

    public override string ReadFailure { get; }

    public override string FixToSave { get; }

    public override string ShowProblem { get; }

    public override string UnexpectedFailure { get; }

    public override string DraftOffer { get; }

    public override string Restore { get; }

    public override string RestoreBlocked { get; }

    public override string DragPerButton { get; }

    public override string DefaultDrags { get; }

    public override string DragColorPlaceholder { get; }

    public override string DragHelp { get; }

    public override string DragColorProblem { get; }

    public override string FocusedOutput { get; }

}
