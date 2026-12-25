namespace SharpMarker.Configurator;

public sealed partial class SettingsSearchText
{
    public static SettingsSearchText English { get; } = new( )
    {
        Title = "Search results",
        Hint = "Check the spelling, or try fewer or shorter words.",
        Unbound = "unbound",
        TemplateCaption = "Board template",
        AllResults = "All results",
        Scopes = "Results by section",
        BackToResults = "Back to results",
        BackHelp = "Back to results (Alt+Left). Alt+Right opens the result again.",
        EmptyFormat = "No settings match “{0}”.",
        OneResultOneSectionFormat = "{0} result in {1} section",
        OneResultManySectionsFormat = "{0} result in {1} sections",
        ManyResultsOneSectionFormat = "{0} results in {1} section",
        ManyResultsManySectionsFormat = "{0} results in {1} sections",
        GroupTitleFormat = "{0} · {1}",
        ResultNameFormat = "{0}, {1}",
        ChordSeparator = ", ",
        TemplateDescriptionFormat = "Board template · {0}",
        CommandDescriptionFormat = "{0} · {1}",
        ChangedCommandDescriptionFormat = "{0} · {1} · default {2}",
        OneScopeNameFormat = "{0}, {1} result",
        ManyScopeNameFormat = "{0}, {1} results",
        OneScopeSummaryFormat = "{0} · {1} result",
        ManyScopeSummaryFormat = "{0} · {1} results"
    };
}
