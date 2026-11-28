using System.Diagnostics;
using System.Text.Json.Nodes;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Assert each acknowledged keyboard transition independently; a correct final edge count is insufficient.</summary>
internal sealed class HoldSteps(
    OwnedOverlay overlay,
    ShortcutPortal portal,
    HoldKeyboardDriver keyboard,
    JsonObject provenance,
    CancellationToken cancellation )
{
    internal const int QuietMilliseconds = 500;

    public JsonArray Cases { get; } = [];

    private JsonArray _steps = [];

    public void Begin( ) => _steps = [];

    public async Task Key( string command, string? expected = null )
    {
        await keyboard
            .Send( command )
            .ConfigureAwait( false );

        await Observe( command, expected )
            .ConfigureAwait( false );
    }

    public async Task Observe( string stage, string? expected = null )
    {
        var started = Stopwatch.GetTimestamp( );
        var edges = new JsonArray( );
        if ( expected is not null )
        {
            try
            {
                Add( await portal
                    .Notification( cancellation )
                    .ConfigureAwait( false ) );
            }
            catch ( TimeoutException )
            {
                // Missing edges fail this step; retain later cases as independent diagnostic evidence.
            }
        }

        await Task
            .Delay( QuietMilliseconds, cancellation )
            .ConfigureAwait( false );

        while ( portal.TryNotification( out var extra ) )
        {
            Add( extra! );
        }

        var passed = expected is null
            ? edges.Count == 0
            : edges.Count == 1 &&
              edges[0]?[ToolingTokens.PropertyNames.Name]
                  ?.GetValue<string>( ) ==
              expected &&
              edges[0]?[LocalNames.CurrentSession]
                  ?.GetValue<bool>( ) ==
              true;

        _steps.Add( new JsonObject
        {
            [LocalNames.Stage] = stage,
            [LocalNames.Expected] = expected,
            [PropertyNames.Edges] = edges,
            [LocalNames.ObservedMs] = Stopwatch.GetElapsedTime( started )
                .TotalMilliseconds,
            [ToolingTokens.PropertyNames.Passed] = passed
        } );

        void Add( ShortcutEdge edge ) =>
            edges.Add( new JsonObject { [ToolingTokens.PropertyNames.Name] = edge.Name, [LocalNames.CurrentSession] = portal.IsCurrent( edge ) } );
    }

    public void Assert( string stage, bool passed ) =>
        _steps.Add( new JsonObject { [LocalNames.Stage] = stage, [ToolingTokens.PropertyNames.Passed] = passed } );

    public void Record( string name )
    {
        var passed = _steps.All( step => step?[ToolingTokens.PropertyNames.Passed]
                                             ?.GetValue<bool>( ) ==
                                         true );

        Cases.Add( new JsonObject
        {
            [ToolingTokens.PropertyNames.Name] = name,
            [PropertyNames.Steps] = _steps,
            [ToolingTokens.PropertyNames.Passed] = passed
        } );

        overlay.Keep( ProtocolNames.EdgesJson,
            new JsonObject { [ProtocolNames.ProofBinary] = provenance.DeepClone( ), [PropertyNames.Cases] = Cases.DeepClone( ) } );

        Console.WriteLine( $"{name}: {(passed ? "PASS" : "FAIL")}" );
    }
}

file static class LocalNames
{
    internal const string CurrentSession = "current_session";

    internal const string Expected = "expected";

    internal const string ObservedMs = "observed_ms";

    internal const string Stage = "stage";
}
