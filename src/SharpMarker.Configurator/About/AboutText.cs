using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The About dialog's captions, links and copy messages, with one instance for each language.</summary>
public sealed partial class AboutText
{
    public required string Copied { get; init; }

    public required string CopyVersion { get; init; }

    public required string CopyCommit { get; init; }

    public required string Version { get; init; }

    public required string Commit { get; init; }

    public required string UnavailableCommit { get; init; }

    public required string UnavailableCommitHelp { get; init; }

    public required string CopyDetails { get; init; }

    public required string CopyDetailsHelp { get; init; }

    public required string Close { get; init; }

    public required string ClipboardUnavailable { get; init; }

    public required string OpenReleasePage { get; init; }

    public required string Website { get; init; }

    public required string Documentation { get; init; }

    public required string DocumentationDetail { get; init; }

    public required string ReleaseNotes { get; init; }

    public required string ReleaseNotesDetail { get; init; }

    public required string ReportProblem { get; init; }

    public required string ReportProblemDetail { get; init; }

    public required string License { get; init; }

    public required string SourceCommitFormat { get; init; }

    public required string CopyFailureFormat { get; init; }

    public required string UpdateAvailableFormat { get; init; }

    public required string ReleasePageFailureFormat { get; init; }

    public required string LinkFailureFormat { get; init; }

    public required string DetailsFormat { get; init; }

    public required string MissingCommit { get; init; }

    public string SourceCommit( string revision ) => string.Format( CultureInfo.InvariantCulture, SourceCommitFormat, revision );

    public string CopyFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, CopyFailureFormat, detail );

    public string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, UpdateAvailableFormat, version );

    public string ReleasePageFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, ReleasePageFailureFormat, detail );

    public string LinkFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, LinkFailureFormat, detail );

    public string Details( BuildInfo build ) =>
        string.Format( CultureInfo.InvariantCulture, DetailsFormat, BuildInfo.ProductName, build.Version, build.Revision ?? MissingCommit );
}
