using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class WorkerNoticesText
{
    public abstract string UpdateCurrent( string version );

    public abstract string UpdateSourceAvailable( string main, string revision, string checkout );

    public abstract string UpdateFailed( string reason );

    public abstract string UpdateSkipped( string reason );

    public abstract string GitCheckFailed( string reason );

    public abstract string ReleaseHttpFailed( int code );

    public abstract string ReleaseAvailable( string candidate, string current, string page );
}

public sealed partial class EnglishWorkerNoticesText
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
