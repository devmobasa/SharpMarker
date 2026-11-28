using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber's radial menu: a middle press or the command opens it around the pointer; a click or a flick picks a tool, a group opens
/// its tools, a colour or the size applies as the toolbar's do, and Escape, the centre or a press outside close it without drawing.
/// </summary>
public sealed partial class RadialMenuTests
{
    private static readonly Point2 Center = new( 400, 300 );

    private const float ToolRing = 72;

    private const float ChildRing = 127;

    private const float ColorRing = 163;

    private const float SizeRing = 184;
}
