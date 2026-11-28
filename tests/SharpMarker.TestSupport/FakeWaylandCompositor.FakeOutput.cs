using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.TestSupport;

/// <summary>What a fake output reports: <c>wl_output</c> name, mode and transform, and its xdg-output logical rectangle.</summary>
internal sealed record FakeOutput( string Name, int ModeWidth, int ModeHeight, int X, int Y, int LogicalWidth, int LogicalHeight )
{
    internal string Make { get; init; } = "Fake";

    internal string Model { get; init; } = "Monitor";

    /// <summary>The `wl_output` version the client bound, set when it binds.</summary>
    internal uint BoundVersion { get; init; }
}

/// <summary>The xdg-output metadata and atomic done used by output-discovery and overlay fixtures.</summary>
internal static class FakeOutputMessages
{
    /// <summary>`wl_output` version that added the scale and done events.</summary>
    private const uint DoneVersion = 2;

    /// <summary>`wl_output` version that added the name and description events.</summary>
    private const uint NamedVersion = 4;

    /// <summary>The events after geometry and mode, as far as the bound version has them: a version 1 output gets none.</summary>
    internal static void SendDetails( FakeWaylandCompositor owner, uint output, FakeOutput geometry, uint version )
    {
        if ( version < DoneVersion )
        {
            return;
        }

        owner.Send( output, 3, FakeWaylandCompositor.I32( 2 ) );
        if ( version >= NamedVersion )
        {
            owner.Send( output, 4, FakeWaylandCompositor.Str( geometry.Name ) );
            owner.Send( output, 5, FakeWaylandCompositor.Str( $"Fake {geometry.Name}" ) );
        }

        owner.Send( output, 2 );
    }

    /// <summary>A scale change sent at once, followed by done only when <paramref name="commit"/> is set, for a client that never syncs.</summary>
    internal static void SendScale( FakeWaylandCompositor owner, string name, int scale, bool commit )
    {
        var output = owner.OutputObject( name );
        owner.Send( output, 3, FakeWaylandCompositor.I32( scale ) );
        if ( commit )
        {
            owner.Send( output, 2 );
        }
    }

    /// <summary>A done event alone, which commits whatever the output sent since its last one.</summary>
    internal static void SendDone( FakeWaylandCompositor owner, string name ) => owner.Send( owner.OutputObject( name ), 2 );

    internal static void SendXdg( FakeWaylandCompositor owner, uint xdgOutput, uint output, FakeOutput geometry )
    {
        owner.Send( xdgOutput, 0, FakeWaylandCompositor.I32( geometry.X ), FakeWaylandCompositor.I32( geometry.Y ) );
        owner.Send( xdgOutput, 1, FakeWaylandCompositor.I32( geometry.LogicalWidth ), FakeWaylandCompositor.I32( geometry.LogicalHeight ) );
        owner.Send( xdgOutput, 3, FakeWaylandCompositor.Str( $"xdg-{geometry.Name}" ) );
        owner.Send( xdgOutput, 4, FakeWaylandCompositor.Str( $"Fake xdg-{geometry.Name}" ) );
        if ( geometry.BoundVersion >= DoneVersion )
        {
            owner.Send( output, 2 );
        }
    }
}
