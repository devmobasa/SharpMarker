namespace SharpMarker.Configurator;

public sealed partial class AboutText
{
    public static AboutText English { get; } = new( )
    {
        Copied = "Copied ✓",
        CopyVersion = "Copy version",
        CopyCommit = "Copy commit",
        Version = "Version",
        Commit = "Commit",
        UnavailableCommit = "Source commit unavailable",
        UnavailableCommitHelp = "This build did not record a recognizable source commit.",
        CopyDetails = "Copy details",
        CopyDetailsHelp = "Copy the product name, version and source commit",
        Close = "Close",
        ClipboardUnavailable = "the clipboard is unavailable.",
        OpenReleasePage = "Open the release page; nothing is downloaded.",
        Website = "Website",
        Documentation = "Documentation",
        DocumentationDetail = "Setup, config, troubleshooting",
        ReleaseNotes = "Release notes",
        ReleaseNotesDetail = "What changed in each version",
        ReportProblem = "Report a problem",
        ReportProblemDetail = "Opens wayscriber.com · your app details come along",
        License = "MIT licensed · made for Wayland",
        SourceCommitFormat = "Source commit {0}",
        CopyFailureFormat = "Could not copy: {0}",
        UpdateAvailableFormat = "Update available: {0}",
        ReleasePageFailureFormat = "Could not open the release page: {0}",
        LinkFailureFormat = "Could not open the page: {0}",
        DetailsFormat = "{0}\nVersion: {1}\nCommit: {2}",
        MissingCommit = "unavailable"
    };
}
