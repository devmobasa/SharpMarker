using System.Diagnostics;
using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

/// <summary>The private process and control boundary shared by owned compositor proofs.</summary>
public interface IOwnedCompositor : IDisposable
{
    string Root { get; }

    string Output { get; }

    Dictionary<string, string> Environment { get; }

    Process Spawn( IReadOnlyList<string> command, string name, IReadOnlyDictionary<string, string>? extra = null, bool input = false,
        bool confined = false, bool memoryLog = false, bool gpu = false );

    Task<string> Control( IEnumerable<string> arguments, CancellationToken cancellation = default );

    Task<JsonArray> Monitors( CancellationToken cancellation = default );

    void Stop( Process child );

    void SignalApplication( Process child, HarnessSignal signal );

    string TracePath( string name );
}
