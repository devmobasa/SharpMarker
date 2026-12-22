using System.Collections.Frozen;

namespace SharpMarker.Interaction.Localization;

/// <summary>Why the macOS and Windows hosts could not read or save a file of their settings profile.</summary>
public abstract class HostProfileText
{
    public abstract FrozenDictionary<HostSetting, string> Settings { get; }

    public abstract string NotLoaded( string reason );

    public abstract string NotReloaded( string reason );

    public abstract string NotSaved( string setting, string reason );

    public abstract string TourStaysOff( string file, string problem );

    public abstract string ReloadedMeanwhile { get; }

    public abstract string FileKept( string file );

    public abstract string FileNotSaved( string file, string problem );

    public abstract string StylesNotSaved( string problem );

    public abstract string OriginalKept( string file, string problem );

    public abstract string DefaultsWithCopy( string file, string copy, string problem );

    public abstract string DefaultsUntilFixed( string file, string problem );

    public abstract string Unreadable( string problem );

    public abstract string Busy { get; }
}
