namespace SharpMarker.Rendering;

/// <summary>
/// One context owns native cache entries; eviction disposes the entry immediately. The least recently used entry goes first, found in constant
/// time. A frame is what is used between two <see cref="Trim"/> calls.
/// </summary>
/// <param name="keepsFrame">
/// Whether an entry the current frame has used outranks a new one. A full repaint asks for every entry in the same order each frame, so once
/// they outgrow the budget plain recency would evict each entry just before the next frame asks for it. With this set the budget keeps the
/// entries it already holds, and an entry that does not fit, or is larger than the whole budget, is only lent to the draw that asked for it,
/// until the next such entry or the frame's end. What is kept never exceeds the budget, and at most one entry is lent beyond it.
/// </param>
internal sealed class NativeCache<TKey, TValue>( long budget, bool keepsFrame = false ) : IDisposable where TKey : notnull where TValue : IDisposable
{
    private sealed class Entry( TKey key, TValue value, long bytes )
    {
        internal TKey Key { get; } = key;

        internal TValue Value { get; } = value;

        internal long Bytes { get; } = bytes;

        internal long Stamp { get; set; }
    }

    private readonly Dictionary<TKey, LinkedListNode<Entry>> _entries = [];

    /// <summary>Least recently used first.</summary>
    private readonly LinkedList<Entry> _order = [];

    private readonly List<TKey> _retired = [];

    /// <summary>The entry lent to the current draw because it did not fit; it is not counted in the budget and goes at the next one.</summary>
    private Entry? _lent;

    private long _stamp;

    /// <summary>The first stamp of the current frame.</summary>
    private long _frameStart;

    private long _bytes;

    internal CacheUsage Usage => new( _entries.Count + (_lent is null ? 0 : 1), _bytes + (_lent?.Bytes ?? 0) );

    internal bool TryGet( TKey key, out TValue value )
    {
        if ( _entries.TryGetValue( key, out var node ) )
        {
            _order.Remove( node );
            _order.AddLast( node );
            node.Value.Stamp = ++_stamp;
            value = node.Value.Value;

            return true;
        }

        if ( _lent is { } lent && EqualityComparer<TKey>.Default.Equals( lent.Key, key ) )
        {
            value = lent.Value;

            return true;
        }

        value = default!;

        return false;
    }

    /// <summary>Whether the budget keeps the key's entry, rather than only lending it to the current draw.</summary>
    internal bool Keeps( TKey key ) => _entries.ContainsKey( key );

    internal void Put( TKey key, TValue value, long bytes )
    {
        Remove( key );
        var entry = new Entry( key, value, bytes ) { Stamp = ++_stamp };

        // An entry larger than the whole budget could never be kept: it is lent at once, so it neither empties the cache nor outlives its draw.
        if ( keepsFrame && bytes > budget )
        {
            Lend( entry );

            return;
        }

        while ( _bytes + bytes > budget && _order.First is { } oldest && CanEvict( oldest.Value ) )
        {
            RemoveNode( oldest );
        }

        // What the frame has used stays; the current draw borrows this entry until the next one that does not fit or the frame's end.
        if ( keepsFrame && _bytes + bytes > budget )
        {
            Lend( entry );

            return;
        }

        // Without keepsFrame the current draw may borrow this entry too: an oversized last entry is retired at the frame boundary.
        _entries.Add( key, _order.AddLast( entry ) );
        _bytes += bytes;
    }

    /// <summary>Lends the entry to the current draw in place of the one lent before, whose draw has finished.</summary>
    private void Lend( Entry entry )
    {
        ReturnLent( );
        _lent = entry;
    }

    /// <summary>Whether an entry may make room for a new one: any entry, or with <c>keepsFrame</c> one the current frame has not used.</summary>
    private bool CanEvict( Entry entry ) => !keepsFrame || entry.Stamp < _frameStart;

    internal void Trim( bool keepLast = false )
    {
        ReturnLent( );
        while ( _bytes > budget && _order.Count > (keepLast ? 1 : 0) )
        {
            RemoveNode( _order.First! );
        }

        _frameStart = _stamp + 1;
    }

    internal void Retain( IReadOnlySet<TKey> live )
    {
        _retired.Clear( );
        foreach ( var key in _entries.Keys )
        {
            if ( !live.Contains( key ) )
            {
                _retired.Add( key );
            }
        }

        foreach ( var key in _retired )
        {
            Remove( key );
        }

        _retired.Clear( );
        if ( _lent is { } lent && !live.Contains( lent.Key ) )
        {
            ReturnLent( );
        }
    }

    internal void Remove( TKey key )
    {
        if ( _entries.TryGetValue( key, out var node ) )
        {
            RemoveNode( node );
        }

        if ( _lent is { } lent && EqualityComparer<TKey>.Default.Equals( lent.Key, key ) )
        {
            ReturnLent( );
        }
    }

    private void RemoveNode( LinkedListNode<Entry> node )
    {
        _entries.Remove( node.Value.Key );
        _order.Remove( node );
        _bytes -= node.Value.Bytes;
        node.Value.Value.Dispose( );
    }

    private void ReturnLent( )
    {
        _lent?.Value.Dispose( );
        _lent = null;
    }

    public void Dispose( )
    {
        foreach ( var entry in _order )
        {
            entry.Value.Dispose( );
        }

        _entries.Clear( );
        _order.Clear( );
        _bytes = 0;
        ReturnLent( );
    }
}
