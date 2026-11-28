using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>A monitor's host as the display owner keeps it, which the monitor policy reads as it decides; every read is on the owner thread.</summary>
public interface IMonitorHost
{
    /// <summary>Its output's place in the desktop layout, in logical pixels; the origin while its output's geometry is unknown.</summary>
    Point2 Origin { get; }

    /// <summary>Its surface's size, in logical pixels.</summary>
    Size2 Size { get; }

    /// <summary>The registry id, for this connection, of the output it is on, which its role was matched by; null while it is on none.</summary>
    uint? OutputId { get; }

    /// <summary>It has shown a frame.</summary>
    bool Mapped { get; }
}
