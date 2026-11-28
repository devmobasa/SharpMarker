using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>A monitor's host as a display owner would keep it, for the monitor policy's tests; 400 by 240 logical pixels unless a test says.</summary>
internal sealed class StandInHost( string name, Point2 origin = default, uint? output = null ) : IMonitorHost
{
    public Point2 Origin { get; set; } = origin;

    public Size2 Size { get; set; } = new( 400, 240 );

    public uint? OutputId { get; set; } = output;

    public bool Mapped { get; set; } = true;

    public override string ToString( ) => name;
}
