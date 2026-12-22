using System.Collections.Frozen;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices of the macOS and Windows hosts. The app argument is the build's own name, so no notice names the wrong system.</summary>
public abstract class HostNoticesText
{
    public abstract FrozenDictionary<HostFeature, string> Features { get; }

    /// <summary>Says that the host named by <paramref name="app"/>, such as "Wayscriber for Windows", has no part that does this.</summary>
    public abstract string FeatureUnavailable( string feature, string app );

    public abstract string FixedSetting( string app );

    /// <summary>Says where new versions are, for a build that cannot look for them itself.</summary>
    public abstract string UpdatesUnavailable( string app, string page );

    /// <summary>The tray entry that opens the page of a newer release.</summary>
    public abstract string UpdateAvailable( string version );
}
