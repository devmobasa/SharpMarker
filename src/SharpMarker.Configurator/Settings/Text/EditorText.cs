using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The Settings window's own captions, messages and page notes, with one instance for each language. A property whose name ends in
/// <c>Format</c> is a pattern that only the methods and computed properties of this class fill in.
/// </summary>
public sealed partial class EditorText
{
    public required string Unsaved { get; init; }

    public required string Saved { get; init; }

    public required string StylesConflict { get; init; }

    public required string StylesBroken { get; init; }

    public required string StylesLabel { get; init; }

    public required string AddFont { get; init; }

    public required string EmptyFontCycle { get; init; }

    public required string DefaultSessionFile { get; init; }

    public required string About { get; init; }

    public required string ResetAll { get; init; }

    public required string ResetAllHelp { get; init; }

    public required string ResetPage { get; init; }

    public required string SearchPlaceholderFormat { get; init; }

    public required string WindowTitle { get; init; }

    public required string AutosaveNote { get; init; }

    public required string FollowRuntimeUndoLimit { get; init; }

    public required string ContinueEditing { get; init; }

    public required string DiscardAndClose { get; init; }

    public required string SaveAndClose { get; init; }

    public required string Settings { get; init; }

    public required string SettingsSections { get; init; }

    public required string ReloadHelp { get; init; }

    public required string CopyPath { get; init; }

    public required string Search { get; init; }

    public required string Save { get; init; }

    public required string SaveAndApply { get; init; }

    public required string SavedFileFormat { get; init; }

    public required string Discard { get; init; }

    public required string Reload { get; init; }

    public required string ReplaceBroken { get; init; }

    public required string DiscardAndReload { get; init; }

    public required string Overwrite { get; init; }

    public required string Loading { get; init; }

    public required string CloseQuestion { get; init; }

    public required string ConfigConflict { get; init; }

    public required string ConfigBroken { get; init; }

    public required string FontCatalogUnavailable { get; init; }

    public required string ReadFailure { get; init; }

    public required string FixToSave { get; init; }

    public required string ShowProblem { get; init; }

    public required string UnexpectedFailure { get; init; }

    public required string DraftOffer { get; init; }

    public required string Restore { get; init; }

    public required string RestoreBlocked { get; init; }

    public required string DragPerButton { get; init; }

    public required string DefaultDrags { get; init; }

    public required string DragColorPlaceholder { get; init; }

    public required string DragHelp { get; init; }

    public required string DragColorProblem { get; init; }

    public required string FocusedOutput { get; init; }

    public required IReadOnlyList<string> Smoothing { get; init; }

    public required IReadOnlyList<string> Recognition { get; init; }

    public required IReadOnlyDictionary<string, string> Drags { get; init; }

    public required string AddFontLabelFormat { get; init; }

    public required string CopyFailureFormat { get; init; }

    public required string SaveFailureFormat { get; init; }

    /// <summary>Asks before more than one unsaved change is discarded.</summary>
    public required string DiscardQuestionFormat { get; init; }

    public required string FontUnavailableFormat { get; init; }

    public required string OneBindingConflictFormat { get; init; }

    public required string ManyBindingConflictsFormat { get; init; }

    public required string DocumentNoteFormat { get; init; }

    public required string PercentFormat { get; init; }

    public required string PixelsFormat { get; init; }

    public required string AdjacentUnitFormat { get; init; }

    public required string ButtonHeadingFormat { get; init; }

    public required string DragToolLabelFormat { get; init; }

    public required string DragColorLabelFormat { get; init; }

    /// <summary>Whether drag tool and colour labels lower-case the mouse-button caption, as English does.</summary>
    public required bool LowercaseDragButton { get; init; }

    public required string WindowsCaptureDescription { get; init; }

    public required string WindowsCaptureEnabledHelp { get; init; }

    public required string WindowsCaptureDirectoryHelp { get; init; }

    public required string WindowsCaptureFilenameHelp { get; init; }

    public required string WindowsPdfFilenameHelp { get; init; }

    public required string WindowsCaptureClipboardHelp { get; init; }

    public required string EmptyFilenameTemplate { get; init; }

    public required string ExampleBoard { get; init; }

    public required string ExamplePage { get; init; }

    public required string SavesAsFormat { get; init; }

    public required string UnknownPlaceholderFormat { get; init; }

    /// <summary>A number setting's description followed by the range its box takes.</summary>
    public required string DescriptionWithRangeFormat { get; init; }

    /// <summary>A number setting's description followed by the least its box takes, when nothing but the number's type limits it above.</summary>
    public required string DescriptionWithMinimumFormat { get; init; }

    /// <summary>Below a box that must hold something: what the configuration uses while it is empty.</summary>
    public required string EmptyTextProblemFormat { get; init; }

    public required string OcrLanguagesProblemFormat { get; init; }

    public required string LabelTemplateProblem { get; init; }

    public required string NumberProblem { get; init; }

    public required string General { get; init; }

    public required string GroupSectionFormat { get; init; }

    public required string GroupExpandedFormat { get; init; }

    public required string GroupCollapsedFormat { get; init; }

    public required string ChangedValueFormat { get; init; }

    public required string Changed { get; init; }

    public required string EverythingDefault { get; init; }

    public required string ChangedSectionFormat { get; init; }

    public required string OneChangedShortcutFormat { get; init; }

    public required string ManyChangedShortcutsFormat { get; init; }

    /// <summary>The Keybindings page's note in the Windows preview: where its shortcuts work, and where the Windows-wide ones are set.</summary>
    public required string WindowsShortcutScopeFormat { get; init; }

    public string WindowsShortcutScope => string.Format( CultureInfo.InvariantCulture, WindowsShortcutScopeFormat, BuildInfo.ProductName );

    public required string IncludeNewMonitors { get; init; }

    public required string IncludeNewMonitorsNote { get; init; }

    public required string ConnectedMonitors { get; init; }

    public required string SavedMonitorRoles { get; init; }

    public required string MonitorDiscoveryUnavailable { get; init; }

    public required string MonitorDiscoveryFailed { get; init; }

    public required string UnnamedMonitor { get; init; }

    public required string MonitorJoins { get; init; }

    public required string MonitorLeftOut { get; init; }

    public required string GiveMonitorRole { get; init; }

    public required string MonitorRebind { get; init; }

    public required string MonitorDetailsFormat { get; init; }

    public required string MonitorUnknownGeometryFormat { get; init; }

    public required string MonitorIdentityUnavailable { get; init; }

    public required string MonitorRoleFormat { get; init; }

    public required string GiveMonitorRoleFormat { get; init; }

    public required string WindowsPrimaryDisplay { get; init; }

    public required string WindowsDisplay { get; init; }

    public required string WindowsLegacyDisplayFormat { get; init; }

    public required string WindowsMirroredDisplayFormat { get; init; }

    public required string WindowsAmbiguousDisplayFormat { get; init; }

    public required string WindowsUnavailableIdentityDisplayFormat { get; init; }

    public required string WindowsPreferredDisplayHelp { get; init; }

    public required string WindowsUnavailableDisplayFormat { get; init; }

    /// <summary>The Overlay page's Monitors card: the roles of the monitors taking part, and the monitor that keeps the toolbar.</summary>
    public required string MonitorsTitle { get; init; }

    public required string MonitorsNote { get; init; }

    public required string NoMonitorRoles { get; init; }

    public required string ToolbarMonitor { get; init; }

    public required string ToolbarFollowsPointer { get; init; }

    public required string RemoveMonitor { get; init; }

    /// <summary>What Remove is called for a screen reader: removing the named role.</summary>
    public required string RemoveMonitorNamedFormat { get; init; }

    public required string ForgetMonitors { get; init; }

    public required string ForgetMonitorsQuestion { get; init; }

    /// <summary>The Monitors card under Changed settings: the toolbar monitor, and how many monitors have a role.</summary>
    public required string OneRoleMonitorsSummaryFormat { get; init; }

    public required string ManyRolesMonitorsSummaryFormat { get; init; }

    public required string WindowsSessionLocationHelpFormat { get; init; }

    public string WindowsSessionLocationHelp => string.Format( CultureInfo.InvariantCulture, WindowsSessionLocationHelpFormat, BuildInfo.ProductName );

    public required string WindowsSessionLocationUnavailable { get; init; }

    public required string WindowsSessionLocationFormat { get; init; }

    public required string WindowsUpdatesDescription { get; init; }

    public required string WindowsUpdateCheckHelp { get; init; }

    public required string WindowsUpdateNotifyHelp { get; init; }

    public string SearchPlaceholder( string shortcut ) => string.Format( CultureInfo.InvariantCulture, SearchPlaceholderFormat, shortcut );

    public string SavedFile( string file ) => string.Format( CultureInfo.InvariantCulture, SavedFileFormat, file );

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

    public string AddFontLabel( string label ) => string.Format( CultureInfo.InvariantCulture, AddFontLabelFormat, label );

    public string CopyFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, CopyFailureFormat, detail );

    public string SaveFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, SaveFailureFormat, detail );

    public string DiscardQuestion( int count ) => string.Format( CultureInfo.InvariantCulture, DiscardQuestionFormat, count );

    public string FontUnavailable( string key ) => string.Format( CultureInfo.InvariantCulture, FontUnavailableFormat, key );

    public string BindingConflicts( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OneBindingConflictFormat : ManyBindingConflictsFormat, count );

    public string DocumentNote( string label, string detail ) => string.Format( CultureInfo.InvariantCulture, DocumentNoteFormat, label, detail );

    public string Percent( double value ) => string.Format( CultureInfo.InvariantCulture, PercentFormat, value );

    public string Pixels( string value ) => string.Format( CultureInfo.InvariantCulture, PixelsFormat, value );

    public string AdjacentUnit( double value, string? unit ) => string.Format( CultureInfo.InvariantCulture, AdjacentUnitFormat, value, unit );

    public string ButtonHeading( string label ) => string.Format( CultureInfo.InvariantCulture, ButtonHeadingFormat, label );

    public string DragToolLabel( string button, string gesture ) =>
        string.Format( CultureInfo.InvariantCulture, DragToolLabelFormat, DragButton( button ), gesture );

    public string DragColorLabel( string button, string gesture ) =>
        string.Format( CultureInfo.InvariantCulture, DragColorLabelFormat, DragButton( button ), gesture );

    public string SavesAs( string path ) => string.Format( CultureInfo.InvariantCulture, SavesAsFormat, path );

    public string UnknownPlaceholder( string token ) => string.Format( CultureInfo.InvariantCulture, UnknownPlaceholderFormat, token );

    public string DescriptionWithRange( string description, string range ) =>
        string.Format( CultureInfo.InvariantCulture, DescriptionWithRangeFormat, description, range );

    public string DescriptionWithMinimum( string description, string minimum ) =>
        string.Format( CultureInfo.InvariantCulture, DescriptionWithMinimumFormat, description, minimum );

    public string EmptyTextProblem( string fallback ) => string.Format( CultureInfo.InvariantCulture, EmptyTextProblemFormat, fallback );

    public string OcrLanguagesProblem( string fallback ) => string.Format( CultureInfo.InvariantCulture, OcrLanguagesProblemFormat, fallback );

    public string GroupSection( string group, string section ) => string.Format( CultureInfo.InvariantCulture, GroupSectionFormat, group, section );

    public string GroupExpanded( string group ) => string.Format( CultureInfo.InvariantCulture, GroupExpandedFormat, group );

    public string GroupCollapsed( string group ) => string.Format( CultureInfo.InvariantCulture, GroupCollapsedFormat, group );

    public string ChangedValue( string label, string value ) => string.Format( CultureInfo.InvariantCulture, ChangedValueFormat, label, value );

    public string ChangedSection( string title, int count ) => string.Format( CultureInfo.InvariantCulture, ChangedSectionFormat, title, count );

    public string ChangedShortcuts( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? OneChangedShortcutFormat : ManyChangedShortcutsFormat, count );

    public string MonitorRole( string role ) => string.Format( CultureInfo.InvariantCulture, MonitorRoleFormat, role );

    public string GiveMonitorRoleNamed( string name ) => string.Format( CultureInfo.InvariantCulture, GiveMonitorRoleFormat, name );

    public string MonitorDetails( ConnectedOutput output )
    {
        var identity = string.Join( ' ', new[] { output.Make, output.Model }.Where( value => !string.IsNullOrEmpty( value ) ) );
        if ( identity.Length == 0 )
        {
            identity = MonitorIdentityUnavailable;
        }

        if ( output.Logical is not { } logical )
        {
            return string.Format( CultureInfo.InvariantCulture, MonitorUnknownGeometryFormat, identity, output.Scale );
        }

        return string.Format( CultureInfo.InvariantCulture, MonitorDetailsFormat, identity, logical.Width, logical.Height,
            output.Scale, logical.X, logical.Y );
    }

    public string WindowsLegacyDisplay( string name ) => string.Format( CultureInfo.InvariantCulture, WindowsLegacyDisplayFormat, name );

    public string WindowsUnselectableDisplay( string name, WindowsDisplayIdentityStatus status )
    {
        var format = status switch
        {
            WindowsDisplayIdentityStatus.Mirrored => WindowsMirroredDisplayFormat,
            WindowsDisplayIdentityStatus.Ambiguous => WindowsAmbiguousDisplayFormat,
            _ => WindowsUnavailableIdentityDisplayFormat
        };

        return string.Format( CultureInfo.InvariantCulture, format, name );
    }

    public string WindowsUnavailableDisplay( string name ) => string.Format( CultureInfo.InvariantCulture, WindowsUnavailableDisplayFormat, name );

    public string RemoveMonitorNamed( string role ) => string.Format( CultureInfo.InvariantCulture, RemoveMonitorNamedFormat, role );

    public string MonitorsSummary( string toolbar, int roles ) =>
        string.Format( CultureInfo.InvariantCulture, roles == 1 ? OneRoleMonitorsSummaryFormat : ManyRolesMonitorsSummaryFormat, toolbar, roles );

    public string WindowsSessionLocation( string path ) => string.Format( CultureInfo.InvariantCulture, WindowsSessionLocationFormat, path );

    private string DragButton( string button ) => LowercaseDragButton ? button.ToLowerInvariant( ) : button;
}
