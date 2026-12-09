namespace SharpMarker.Interaction.Localization;

public abstract partial class CaptureText
{
    protected abstract string RecentScreenshotFormat { get; }

    public string RecentScreenshotLabel( string name, DateTimeOffset capturedAt ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, RecentScreenshotFormat, name, capturedAt.ToLocalTime( ) );

    public abstract string CutPreviewFailed( string text );

    public abstract string PxOf( int width, int height, int originalWidth, int originalHeight, string label );
}

public sealed partial class EnglishCaptureText
{
    private readonly string _cutPreviewFailed;

    private readonly string _pxOf;

    public override string CutPreviewFailed( string text ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _cutPreviewFailed, text );

    public override string PxOf( int width, int height, int originalWidth, int originalHeight, string label ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _pxOf, width, height, originalWidth, originalHeight, label );
}
