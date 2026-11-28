using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// A connected output as the display owner reports it, for choosing the monitors the overlay covers. The id lasts one connection and is
/// never saved; the name, make and model are what monitor roles match.
/// </summary>
public sealed record ConnectedMonitor( uint Id, string? Name, string? Make, string? Model, Rect2 Logical )
{
    public string? Description { get; init; }

    public double Scale { get; init; } = 1;

    public bool HasLogicalGeometry { get; init; } = true;
}

/// <summary>
/// The monitors one showing covers at once, each with the name of its role. One left, as when only one monitor with a role is connected,
/// still shows the shared canvas there alone, and a monitor with a role that connects joins it.
/// </summary>
public sealed record MonitorArrangement( ImmutableArray<MonitorTaking> Monitors )
{
    /// <summary>The role of the monitor taking part that keeps the toolbar and keyboard, or none when they follow the pointer.</summary>
    public string? ToolbarRole { get; init; }
}

/// <summary>A connected output taking part, and the name of the role it matched, which a monitor's page is kept under.</summary>
public readonly record struct MonitorTaking( uint Id, string? Role );
