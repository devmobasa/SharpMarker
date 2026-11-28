using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.TestSupport;

/// <summary>A global the fake compositor announces, in announcement order.</summary>
/// <param name = "Name">The registry name.</param>
/// <param name = "Interface">The protocol interface, for example <c>wl_output</c>.</param>
/// <param name = "Version">The advertised version.</param>
/// <param name = "Output">Geometry sent to a bound <c>wl_output</c> and its xdg-output.</param>
internal sealed record FakeGlobal( uint Name, string Interface, uint Version, FakeOutput? Output = null );

/// <summary>How the fake answers <c>wp_presentation.feedback</c> for a commit.</summary>
internal enum FakePresentation
{
    /// <summary>Presented at the commit, after its frame callbacks.</summary>
    Presented,

    /// <summary>Discarded at the commit.</summary>
    Discarded,

    /// <summary>Held until <see cref="FakeWaylandCompositor.ReleaseFeedback"/>.</summary>
    Withheld
}
