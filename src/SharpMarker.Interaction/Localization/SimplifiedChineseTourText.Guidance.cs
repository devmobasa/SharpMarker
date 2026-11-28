using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseTourText : TourText
{
    private readonly string _backgroundSucceeded;

    private readonly string _backgroundFailed;

    internal override TourStep BackgroundStep { get; }

    public override string BackgroundBody { get; }

    public override string BackgroundYes { get; }

    public override string BackgroundNo { get; }

    public override string BackgroundLater { get; }

    public override string BackgroundDaemonDisabled { get; }

    public override string BackgroundSucceeded( string path ) => string.Format( CultureInfo.InvariantCulture, _backgroundSucceeded, path );

    public override string BackgroundFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _backgroundFailed, reason );
}
