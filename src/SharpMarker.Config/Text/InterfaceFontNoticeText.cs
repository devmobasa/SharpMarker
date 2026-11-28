namespace SharpMarker.Config;

/// <summary>Package guidance shared by the overlay and Settings. The missing-font path always uses English.</summary>
public abstract class InterfaceFontNoticeText
{
    public abstract string MissingFonts { get; }
}
