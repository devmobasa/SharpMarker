namespace SharpMarker.Domain;

/// <summary>Canonical English metadata for model consumers. Each UI owns its separate immutable caption snapshot.</summary>
public static class DomainText
{
    public static CaptionsText Captions { get; } = new EnglishCaptionsText( );

    public static ColorCaptionsText ColorCaptions { get; } = new EnglishColorCaptionsText( );
}
