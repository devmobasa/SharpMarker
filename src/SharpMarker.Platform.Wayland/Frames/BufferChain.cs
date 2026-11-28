using global::Wayland;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace SharpMarker.Platform.Wayland;

internal sealed class BufferChain : IDisposable
{
    private readonly List<Slot> _slots = [];

    private readonly Action<SKBitmap> _releaseTarget;

    private readonly Action _released;

    private long _sequence;

    private bool _retired;

    internal BufferChain( WlShm shm, int width, int height, int count, bool lockPages, ILogger logger, Action<SKBitmap> releaseTarget, Action released )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan( count, 1 );
        ArgumentOutOfRangeException.ThrowIfGreaterThan( count, 4 );
        _releaseTarget = releaseTarget;
        _released = released;
        try
        {
            for ( var index = 0; index < count; index++ )
            {
                var slot = new Slot( new( shm, width, height, lockPages, logger ) );
                slot.Buffer.Buffer.Events = new BufferEvents( this, slot );
                _slots.Add( slot );
            }
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    internal Slot? Acquire( )
    {
        if ( _retired )
        {
            return null;
        }

        Slot? newest = null;
        foreach ( var slot in _slots )
        {
            if ( !slot.Busy && (newest is null || slot.LastUse > newest.LastUse) )
            {
                newest = slot;
            }
        }

        if ( newest is null )
        {
            return null;
        }

        // Fresher released storage has less accumulated damage. Keep every slot available
        // when the compositor holds the others; release remains the ownership barrier.
        newest.Busy = true;
        newest.LastUse = ++_sequence;

        return newest;
    }

    internal bool Released => _slots.All( slot => slot.Disposed );

    internal void Retire( )
    {
        _retired = true;
        foreach ( var slot in _slots )
        {
            if ( !slot.Busy )
            {
                RetireSlot( slot );
            }
        }
    }

    private void RetireSlot( Slot slot )
    {
        if ( slot.Disposed )
        {
            return;
        }

        slot.Disposed = true;
        _releaseTarget( slot.Buffer.Bitmap );
        slot.Buffer.Dispose( );
    }

    internal void ReleaseProtocol( )
    {
        foreach ( var slot in _slots )
        {
            slot.Buffer.ReleaseProtocol( );
        }
    }

    internal void DisposeAfterDisconnect( )
    {
        foreach ( var slot in _slots )
        {
            slot.Busy = false; // Disconnect revokes compositor ownership of all submitted storage.
        }

        Dispose( );
    }

    // Only call at startup failure or after null attach + roundtrip released all live buffers.
    public void Dispose( )
    {
        _retired = true;
        foreach ( var slot in _slots )
        {
            if ( slot is { Busy: true, Disposed: false } )
            {
                throw new InvalidOperationException( "A compositor-owned buffer must be released before disposing its pixels." );
            }

            RetireSlot( slot );
        }
    }

    internal sealed class Slot( ShmBuffer buffer )
    {
        internal ShmBuffer Buffer { get; } = buffer;

        internal long LastUse { get; set; }

        internal bool Busy { get; set; }

        internal bool Disposed { get; set; }
    }

    private sealed class BufferEvents( BufferChain owner, Slot slot ) : WlBuffer.IEvents
    {
        public void OnRelease( )
        {
            slot.Busy = false;
            if ( owner._retired )
            {
                owner.RetireSlot( slot );
            }
            else
            {
                owner._released( );
            }
        }
    }
}

public static class BufferScale
{
    public static int Pixels( int logical, uint units )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( logical );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( units );

        return checked(( int ) ((( long ) logical * units + 60) / 120));
    }
}
