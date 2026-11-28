using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText
{
    private readonly string _updateCurrent;

    private readonly string _updateSourceAvailable;

    private readonly string _updateFailed;

    private readonly string _updateSkipped;

    private readonly string _gitCheckFailed;

    private readonly string _releaseHttpFailed;

    private readonly string _releaseAvailable;

    public override string UpdateCurrent( string version ) => string.Format( CultureInfo.InvariantCulture, _updateCurrent, version );

    public override string UpdateSourceAvailable( string main, string revision, string checkout ) =>
        string.Format( CultureInfo.InvariantCulture, _updateSourceAvailable, main, revision, checkout );

    public override string UpdateFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _updateFailed, reason );

    public override string UpdateSkipped( string reason ) => string.Format( CultureInfo.InvariantCulture, _updateSkipped, reason );

    public override string GitCheckFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _gitCheckFailed, reason );

    public override string ReleaseHttpFailed( int code ) => string.Format( CultureInfo.InvariantCulture, _releaseHttpFailed, code );

    public override string ReleaseAvailable( string candidate, string current, string page ) =>
        string.Format( CultureInfo.InvariantCulture, _releaseAvailable, candidate, current, page );
}
