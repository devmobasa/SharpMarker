namespace SharpMarker.App;

/// <summary>Backgrounds and imports share one native-codec slot, including canceled codecs still unwinding.</summary>
internal sealed class ImageDecodeSlot
{
    private readonly SemaphoreSlim _slot = new( 1, 1 );

    // Sanitizing stays outside the codec slot, but shares peak-memory admission with native decodes.
    private readonly SemaphoreSlim _memory = new( 1, 1 );

    internal T RunLargeWork<T>( CancellationToken stop, Func<T> work )
    {
        _memory.Wait( stop );
        try
        {
            return work( );
        }
        finally
        {
            _memory.Release( );
        }
    }

    internal T Run<T>( CancellationToken stop, Func<T> decode )
    {
        _slot.Wait( stop );
        try
        {
            return RunLargeWork( stop, decode );
        }
        finally
        {
            _slot.Release( );
        }
    }

    internal bool TryRun<T>( CancellationToken stop, TimeSpan wait, Func<T> decode, out T? result )
    {
        result = default;
        var begun = System.Diagnostics.Stopwatch.GetTimestamp( );
        if ( !_slot.Wait( wait, stop ) )
        {
            return false;
        }

        try
        {
            var remaining = TimeSpan.FromTicks( Math.Max( 0, (wait - System.Diagnostics.Stopwatch.GetElapsedTime( begun )).Ticks ) );
            if ( !_memory.Wait( remaining, stop ) )
            {
                return false;
            }

            try
            {
                result = decode( );

                return true;
            }
            finally
            {
                _memory.Release( );
            }
        }
        finally
        {
            _slot.Release( );
        }
    }
}
