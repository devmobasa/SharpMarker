using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract class AboutText
{
    public abstract string Copied { get; }

    public abstract string CopyVersion { get; }

    public abstract string CopyCommit { get; }

    public abstract string Version { get; }

    public abstract string Commit { get; }

    public abstract string UnavailableCommit { get; }

    public abstract string UnavailableCommitHelp { get; }

    public abstract string CopyDetails { get; }

    public abstract string CopyDetailsHelp { get; }

    public abstract string Close { get; }

    public abstract string ClipboardUnavailable { get; }

    public abstract string OpenReleasePage { get; }

    public abstract string Website { get; }

    public abstract string Documentation { get; }

    public abstract string DocumentationDetail { get; }

    public abstract string ReleaseNotes { get; }

    public abstract string ReleaseNotesDetail { get; }

    public abstract string ReportProblem { get; }

    public abstract string ReportProblemDetail { get; }

    public abstract string License { get; }

    public abstract string SourceCommit( string revision );

    public abstract string CopyFailure( string detail );

    public abstract string UpdateAvailable( string version );

    public abstract string ReleasePageFailure( string detail );

    public abstract string LinkFailure( string detail );

    public abstract string Details( BuildInfo build );
}

public sealed class EnglishAboutText : AboutText
{
    private readonly string _sourceCommit;

    private readonly string _copyFailure;

    private readonly string _details;

    private readonly string _missingCommit;

    private readonly string _updateAvailable;

    private readonly string _releasePageFailure;

    private readonly string _linkFailure;

    public EnglishAboutText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Copied = transform( "Copied ✓" );
        CopyVersion = transform( "Copy version" );
        CopyCommit = transform( "Copy commit" );
        Version = transform( "Version" );
        Commit = transform( "Commit" );
        UnavailableCommit = transform( "Source commit unavailable" );
        UnavailableCommitHelp = transform( "This build did not record a recognizable source commit." );
        CopyDetails = transform( "Copy details" );
        CopyDetailsHelp = transform( "Copy the product name, version and source commit" );
        Close = transform( "Close" );
        ClipboardUnavailable = transform( "the clipboard is unavailable." );
        OpenReleasePage = transform( "Open the release page; nothing is downloaded." );
        Website = transform( "Website" );
        Documentation = transform( "Documentation" );
        DocumentationDetail = transform( "Setup, config, troubleshooting" );
        ReleaseNotes = transform( "Release notes" );
        ReleaseNotesDetail = transform( "What changed in each version" );
        ReportProblem = transform( "Report a problem" );
        ReportProblemDetail = transform( "Opens wayscriber.com · your app details come along" );
        License = transform( "MIT licensed · made for Wayland" );
        _sourceCommit = transform( "Source commit {0}" );
        _copyFailure = transform( "Could not copy: {0}" );
        _details = transform( "{0}\nVersion: {1}\nCommit: {2}" );
        _missingCommit = transform( "unavailable" );
        _updateAvailable = transform( "Update available: {0}" );
        _releasePageFailure = transform( "Could not open the release page: {0}" );
        _linkFailure = transform( "Could not open the page: {0}" );
    }

    public override string Copied { get; }

    public override string CopyVersion { get; }

    public override string CopyCommit { get; }

    public override string Version { get; }

    public override string Commit { get; }

    public override string UnavailableCommit { get; }

    public override string UnavailableCommitHelp { get; }

    public override string CopyDetails { get; }

    public override string CopyDetailsHelp { get; }

    public override string Close { get; }

    public override string ClipboardUnavailable { get; }

    public override string OpenReleasePage { get; }

    public override string Website { get; }

    public override string Documentation { get; }

    public override string DocumentationDetail { get; }

    public override string ReleaseNotes { get; }

    public override string ReleaseNotesDetail { get; }

    public override string ReportProblem { get; }

    public override string ReportProblemDetail { get; }

    public override string License { get; }

    public override string SourceCommit( string revision ) => string.Format( CultureInfo.InvariantCulture, _sourceCommit, revision );

    public override string CopyFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, _copyFailure, detail );

    public override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, _updateAvailable, version );

    public override string ReleasePageFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, _releasePageFailure, detail );

    public override string LinkFailure( string detail ) => string.Format( CultureInfo.InvariantCulture, _linkFailure, detail );

    public override string Details( BuildInfo build ) =>
        string.Format( CultureInfo.InvariantCulture, _details, BuildInfo.ProductName, build.Version, build.Revision ?? _missingCommit );
}
