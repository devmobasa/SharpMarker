using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText
{
    private readonly string _sessionSaveFailed;

    private readonly string _sessionStorageWarning;

    public override string SessionSaveFailed( string? code ) => string.Format( CultureInfo.InvariantCulture, _sessionSaveFailed, code );

    public override string SessionStorageWarning( long thresholdMiB, long sizeMiB, string directory ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionStorageWarning, thresholdMiB, sizeMiB, directory );
}
