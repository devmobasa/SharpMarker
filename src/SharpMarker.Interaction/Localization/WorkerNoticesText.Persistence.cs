using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class WorkerNoticesText
{
    public abstract string SessionSaveFailed( string? code );

    public abstract string SessionStorageWarning( long thresholdMiB, long sizeMiB, string directory );
}

public sealed partial class EnglishWorkerNoticesText
{
    private readonly string _sessionSaveFailed;

    private readonly string _sessionStorageWarning;

    public override string SessionSaveFailed( string? code ) => string.Format( CultureInfo.InvariantCulture, _sessionSaveFailed, code );

    public override string SessionStorageWarning( long thresholdMiB, long sizeMiB, string directory ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionStorageWarning, thresholdMiB, sizeMiB, directory );
}
