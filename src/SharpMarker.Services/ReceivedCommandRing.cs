using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharpMarker.Services;

public enum ReceivedCommandSource
{
    ActivationSocket,
    Tray,
    PortalShortcut
}

/// <summary>One daemon receipt. Strings are already owned by the command source; adding this value never formats or allocates.</summary>
public readonly record struct ReceivedCommand( DateTimeOffset Time, ReceivedCommandSource Source, string Command, string? Refusal )
{
    public string Result => Refusal is null ? LocalNames.Ran : LocalNames.Refused;
}

public enum ReceivedCommandsState
{
    Available,
    DaemonNotRunning,
    Unsupported,
    Timeout,
    Failed
}

public sealed record ReceivedCommandsReport( ReceivedCommandsState State, ImmutableArray<ReceivedCommand> Entries )
{
    /// <summary>
    /// The daemon's frame timings, carried only on the diagnostics socket: the doctor report moves them to its own <c>performance</c>, so
    /// <c>commandsReceived</c> does not repeat them.
    /// </summary>
    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public FramePerformance? Performance { get; init; }

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    public ToggleShortcutState? ToggleShortcut { get; init; }
}

/// <summary>A single-owner receipt ring. Only an explicit diagnostics read copies it; the input path writes value records in place.</summary>
public sealed class ReceivedCommandRing
{
    public const int Capacity = 20;

    private readonly ReceivedCommand[] _entries = new ReceivedCommand[Capacity];

    private readonly ulong[] _tickets = new ulong[Capacity];

    private ulong _next;

    private int _head;

    private int _count;

    public ulong Add( DateTimeOffset time, ReceivedCommandSource source, string command, string? refusal )
    {
        var ticket = ++_next;
        _tickets[_head] = ticket;
        _entries[_head] = new( time, source, command, refusal );
        _head = (_head + 1) % Capacity;
        _count = Math.Min( Capacity, _count + 1 );

        return ticket;
    }

    public void Refuse( ulong ticket, string reason )
    {
        if ( ticket == 0 )
        {
            return;
        }

        for ( var index = 0; index < Capacity; index++ )
        {
            if ( _tickets[index] == ticket )
            {
                _entries[index] = _entries[index] with { Refusal = reason };

                return;
            }
        }
    }

    public ImmutableArray<ReceivedCommand> Snapshot( )
    {
        var result = ImmutableArray.CreateBuilder<ReceivedCommand>( _count );
        for ( var index = 0; index < _count; index++ )
        {
            result.Add( _entries[(_head - index - 1 + Capacity) % Capacity] );
        }

        return result.MoveToImmutable( );
    }

    public void Clear( )
    {
        Array.Clear( _entries );
        Array.Clear( _tickets );
        _head = 0;
        _count = 0;
    }
}

file static class LocalNames
{
    internal const string Ran = "ran";

    internal const string Refused = "refused";
}
