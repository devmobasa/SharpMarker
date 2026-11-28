using SharpMarker.Config;
using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Localization;

public abstract partial class TourText
{
    public IReadOnlyDictionary<DiscoveryTip, string> DiscoveryMessages { get; }

    public abstract string TouchTapUndo { get; }

    public string TouchGestures( bool tapUndo )
    {
        var zoom = DiscoveryMessages[DiscoveryTip.TouchGestures];

        return tapUndo ? string.Join( ' ', zoom, TouchTapUndo ) : zoom;
    }

    internal abstract TourStep BackgroundStep { get; }

    public abstract string BackgroundBody { get; }

    public abstract string BackgroundYes { get; }

    public abstract string BackgroundNo { get; }

    public abstract string BackgroundLater { get; }

    public abstract string BackgroundDaemonDisabled { get; }

    public abstract string BackgroundSucceeded( string path );

    public abstract string BackgroundFailed( string reason );
}
