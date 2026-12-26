namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageLayoutTests
{
    private const string ScrollMarker = "-scroll-";

    private static readonly int[] RepresentativeScrollOffsets = [100, 500];

    private static readonly string[] CompanionSections =
    [
        AuditNames.About,
        AuditNames.PngPicker,
        AuditNames.SessionPicker
    ];

    private static readonly string[] LengthenedFooterSections =
    [
        AuditNames.DirtyFooter,
        AuditNames.ClosePrompt
    ];

    private static readonly string[] ChineseStateSections =
    [
        AuditNames.PartialSaveFooter,
        AuditNames.PaletteRestore,
        AuditNames.PaletteDelete,
        AuditNames.PresetDelete,
        AuditNames.SlotClear,
        AuditNames.PresetValidation,
        AuditNames.PaletteValidation,
        AuditNames.PaletteNew,
        AuditNames.ProfileMapping,
        AuditNames.ProfileValidation,
        AuditNames.ProfileIdentity,
        AuditNames.BoardEditor,
        AuditNames.BoardValidation,
        AuditNames.BoardRemoval,
        AuditNames.ShortcutEditor,
        AuditNames.ShortcutInvalid,
        AuditNames.ShortcutConflict,
        AuditNames.ShortcutFind,
        AuditNames.ShortcutRecorder,
        AuditNames.ShortcutReset,
        AuditNames.FontPicker,
        AuditNames.DragValidation,
        AuditNames.ColorFlyout,
        AuditNames.ColorFlyoutInvalid,
        AuditNames.ChoiceOpen,
        AuditNames.PathEditors,
        AuditNames.ResetPage,
        AuditNames.ResetAll,
        AuditNames.DirtyFooter,
        AuditNames.ClosePrompt,
        AuditNames.SavedFooter,
        AuditNames.ConflictFooter,
        AuditNames.ConflictClose,
        AuditNames.FailureFooter,
        AuditNames.BrokenConfigFooter,
        AuditNames.BrokenFilesFooter
    ];

    private static readonly string[] ScrollBaseSections = [.. SettingsSections.Order, AuditNames.FontCycle];

    [Fact]
    public void EveryLayoutAuditScenarioExportsUniqueImageNames( )
    {
        var scrollBases = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var section in ScrollBaseSections )
        {
            Assert.True( scrollBases.Add( section ), $"Duplicate scroll audit base: {section}" );
            Assert.DoesNotContain( ScrollMarker, section, StringComparison.Ordinal );
        }

        var exportNames = CollectAuditExportNames( );

        Assert.NotEmpty( exportNames );
        var unique = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var name in exportNames )
        {
            Assert.True( unique.Add( name ), $"Duplicate audit export: {name}" );
        }
    }

    private static List<string> CollectAuditExportNames( )
    {
        var exportNames = new List<string>( );
        foreach ( var minimum in new[] { false, true } )
        {
            foreach ( var pseudo in new bool?[] { false, true, null } )
            {
                AddNonScrollExports( exportNames, SettingsSections.Order, pseudo, minimum );
                AddExports( exportNames, AuditNames.Search, pseudo, minimum );
                AddNonScrollExports( exportNames, CompanionSections, pseudo, minimum );
            }

            AddNonScrollExports( exportNames, ChineseStateSections, null, minimum );
            AddScrollExports( exportNames, ScrollBaseSections, minimum );
        }

        AddNonScrollExports( exportNames, LengthenedFooterSections, true, true );

        return exportNames;
    }

    private static void AddNonScrollExports( List<string> exportNames, IEnumerable<string> sections, bool? pseudo, bool minimum )
    {
        foreach ( var section in sections )
        {
            Assert.DoesNotContain( ScrollMarker, section, StringComparison.Ordinal );
            AddExports( exportNames, section, pseudo, minimum );
        }
    }

    private static void AddScrollExports( List<string> exportNames, IEnumerable<string> sections, bool minimum )
    {
        foreach ( var section in sections )
        {
            foreach ( var offset in RepresentativeScrollOffsets )
            {
                AddExports( exportNames, ScrollSectionName( section, offset ), null, minimum );
            }
        }
    }

    private static void AddExports( List<string> exportNames, string section, bool? pseudo, bool minimum )
    {
        var state = ExportName( section, pseudo, minimum );
        foreach ( var scale in ScreenshotScales.For( state ) )
        {
            exportNames.Add( AboutScreenshotTests.FileName( state, scale ) );
        }
    }

    private static string ExportName( string section, bool? pseudo, bool minimum )
    {
        var locale = pseudo switch
        {
            null => "-chinese",
            true => "-long",
            false => "-english"
        };
        var size = minimum ? "-minimum" : "-normal";

        return "language-" + section + locale + size;
    }

    private static string ScrollSectionName( string section, int offset ) => section + ScrollMarker + offset;

    private static class AuditNames
    {
        public const string About = "about";

        public const string PngPicker = "png-picker";

        public const string SessionPicker = "session-picker";

        public const string Search = "search";

        public const string DirtyFooter = "dirty-footer";

        public const string ClosePrompt = "close-prompt";

        public const string PartialSaveFooter = "partial-save-footer";

        public const string PaletteRestore = "palette-restore";

        public const string PaletteDelete = "palette-delete";

        public const string PresetDelete = "preset-delete";

        public const string SlotClear = "slot-clear";

        public const string PresetValidation = "preset-validation";

        public const string PaletteValidation = "palette-validation";

        public const string PaletteNew = "palette-new";

        public const string ProfileMapping = "profile-mapping";

        public const string ProfileValidation = "profile-validation";

        public const string ProfileIdentity = "profile-identity";

        public const string BoardEditor = "board-editor";

        public const string BoardValidation = "board-validation";

        public const string BoardRemoval = "board-removal";

        public const string ShortcutEditor = "shortcut-editor";

        public const string ShortcutInvalid = "shortcut-invalid";

        public const string ShortcutConflict = "shortcut-conflict";

        public const string ShortcutFind = "shortcut-find";

        public const string ShortcutRecorder = "shortcut-recorder";

        public const string ShortcutReset = "shortcut-reset";

        public const string FontPicker = "font-picker";

        public const string FontCycle = "font-cycle";

        public const string DragValidation = "drag-validation";

        public const string ColorFlyout = "color-flyout";

        public const string ColorFlyoutInvalid = "color-flyout-invalid";

        public const string ChoiceOpen = "choice-open";

        public const string PathEditors = "path-editors";

        public const string ResetPage = "reset-page";

        public const string ResetAll = "reset-all";

        public const string SavedFooter = "saved-footer";

        public const string ConflictFooter = "conflict-footer";

        public const string ConflictClose = "conflict-close";

        public const string FailureFooter = "failure-footer";

        public const string BrokenConfigFooter = "broken-config-footer";

        public const string BrokenFilesFooter = "broken-files-footer";
    }
}
