using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// The writes this process makes to one settings file, so a watcher's read of one is told from an external change. A write is queued
/// with what it writes before it starts and released when it ends, written or not; one that succeeded leaves its file version, and the
/// newest <see cref="Capacity"/> of those are remembered. A read that matches a queued write is that write, seen before its save returned;
/// a read of a remembered version is a late read of an earlier write; anything else is external. The ledger is immutable, so an owner
/// reads it while a worker publishes the next one. Configuration saves are told by observation stamps before they land, so they queue
/// nothing and only remember the versions they leave.
/// </summary>
public sealed class OwnWrites<T>
{
    private readonly ImmutableArray<(int Token, T Content)> _queued;

    private readonly ImmutableArray<SettingsVersion> _written;

    private readonly int _lastToken;

    public OwnWrites( int capacity )
        : this( capacity, [], [], 0 )
    {
    }

    private OwnWrites( int capacity, ImmutableArray<(int Token, T Content)> queued, ImmutableArray<SettingsVersion> written, int lastToken )
    {
        Capacity = capacity;
        _queued = queued;
        _written = written;
        _lastToken = lastToken;
    }

    /// <summary>How many written versions are remembered; an older one read later counts as external.</summary>
    public int Capacity { get; }

    /// <summary>Queues a write of <paramref name="content"/>, named <paramref name="token"/> until <see cref="Release"/>.</summary>
    public OwnWrites<T> Queue( T content, out int token )
    {
        token = _lastToken + 1;

        return new( Capacity, _queued.Add( (token, content) ), _written, token );
    }

    /// <summary>The write named <paramref name="token"/> ended, written or not, so it is no longer queued.</summary>
    public OwnWrites<T> Release( int token ) => new( Capacity, _queued.RemoveAll( entry => entry.Token == token ), _written, _lastToken );

    /// <summary>
    /// Takes the newest queued write that <paramref name="matches"/>, with every write queued before it, as the file has moved past them;
    /// <paramref name="taken"/> says whether one matched.
    /// </summary>
    public OwnWrites<T> TakeQueued( Func<T, bool> matches, out bool taken )
    {
        var index = NewestQueued( matches );
        taken = index >= 0;
        if ( !taken )
        {
            return this;
        }

        return new( Capacity, _queued.RemoveRange( 0, index + 1 ), _written, _lastToken );
    }

    /// <summary>A write succeeded and left <paramref name="version"/>; a write that left none is remembered as nothing.</summary>
    public OwnWrites<T> Wrote( SettingsVersion? version )
    {
        if ( version is null )
        {
            return this;
        }

        var kept = _written.Length < Capacity ? _written : _written.RemoveAt( 0 );

        return new( Capacity, _queued, kept.Add( version ), _lastToken );
    }

    /// <summary>Whether <paramref name="version"/> is one this process wrote, among the newest it remembers.</summary>
    public bool IsWritten( SettingsVersion? version ) => version is { } seen && _written.Contains( seen );

    private int NewestQueued( Func<T, bool> matches )
    {
        for ( var index = _queued.Length - 1; index >= 0; index-- )
        {
            if ( matches( _queued[index].Content ) )
            {
                return index;
            }
        }

        return -1;
    }
}
