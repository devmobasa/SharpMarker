namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCaptureText
{
    private readonly string _cutPreviewFailed;

    private readonly string _pxOf;

    public override string CutPreviewFailed( string text ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _cutPreviewFailed, text );

    public override string PxOf( int width, int height, int originalWidth, int originalHeight, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _pxOf, width, height, originalWidth, originalHeight, label );
}
