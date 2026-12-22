namespace SharpMarker.Configurator;

/// <summary>Control names of the settings window around its pages: the search box, the save bar, the notices and the page resets.</summary>
internal static class EditorNames
{
    internal const string SettingsSearch = "settings_search";

    internal const string SettingsPage = "settings_page";

    internal const string SettingsSections = "settings_sections";

    internal const string PageTitle = "page_title";

    /// <summary>The sidebar list that limits the search results to one section while the box has text.</summary>
    internal const string SearchScopes = "search_scopes";

    /// <summary>The prefix of a scope in that list: <c>all</c> for every result, else the section id.</summary>
    internal const string SearchScopePrefix = "search_scope_";

    internal const string SearchScopeAll = "search_scope_all";

    /// <summary>The button above an opened result's page that returns to the results.</summary>
    internal const string BackToResults = "back_to_results";

    /// <summary>The layer above the window that draws the spotlight on a revealed row.</summary>
    internal const string Spotlight = "settings_spotlight";

    internal const string About = "about";

    internal const string ConfigPath = "config_path";

    internal const string CopyPath = "copy_path";

    internal const string SaveState = "save_state";

    internal const string SaveDetail = "save_detail";

    internal const string SaveProblems = "save_problems";

    /// <summary>The prefix of the button that shows a problem on its page, numbered from the first problem in the list.</summary>
    internal const string ShowProblemPrefix = "show_problem";

    internal const string SaveNotice = "save_notice";

    internal const string Save = "save";

    internal const string Discard = "discard";

    internal const string ContinueEditing = "continue_editing";

    internal const string DiscardAndClose = "discard_and_close";

    internal const string SaveAndClose = "save_and_close";

    internal const string Reload = "reload";

    internal const string StylesBroken = "styles_broken";

    internal const string ResetAll = "reset_all";

    internal const string ResetPagePrefix = "reset_page_";

    /// <summary>The prefix of the choices offered when the settings file changed on disk.</summary>
    internal const string Conflict = "conflict_";

    /// <summary>The prefix of the choices offered when the presets and colours file changed on disk.</summary>
    internal const string StylesConflict = "styles_conflict_";

    /// <summary>The button that puts back the unsaved changes kept from the last time Settings closed.</summary>
    internal const string RestoreDraft = "draft_restore";

    /// <summary>The button that drops those changes.</summary>
    internal const string DiscardDraft = "draft_discard";

    internal const string DiscardSuffix = "discard";

    internal const string ReplaceSuffix = "replace";

    /// <summary>The name of the button that resets a page, from the page's section.</summary>
    internal static string ResetPage( string section ) => ResetPagePrefix + section;

    /// <summary>The name of a section's scope in the search sidebar.</summary>
    internal static string SearchScope( string section ) => SearchScopePrefix + section;
}
