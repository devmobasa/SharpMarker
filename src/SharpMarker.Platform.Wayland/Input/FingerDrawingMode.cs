namespace SharpMarker.Platform.Wayland;

/// <summary>Admission policy for a new finger sequence; a pen tip always takes over a finger contact.</summary>
public enum FingerDrawingMode
{
    UnlessPenNearby,
    Always
}
