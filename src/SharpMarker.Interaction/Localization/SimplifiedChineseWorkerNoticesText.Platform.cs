using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText
{
    private readonly string _noOutputNamed;

    private readonly string _captureBackendFailed;

    private readonly string _captureBackendsFailed;

    public override string NoOutputNamed( string name ) => string.Format( CultureInfo.InvariantCulture, _noOutputNamed, name );

    public override string CaptureBackendFailed( string backend, string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _captureBackendFailed, backend, reason );

    public override string CaptureBackendsFailed( string reasons ) => string.Format( CultureInfo.InvariantCulture, _captureBackendsFailed, reasons );
}
