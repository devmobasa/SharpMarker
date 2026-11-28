namespace SharpMarker.DesktopPreview;

/// <summary>Import, clipboard validation and stored-image decodes share one bounded native-codec owner.</summary>
internal sealed class PreviewImageCodec
{
    private readonly SemaphoreSlim _slot = new( 1, 1 );

    internal T Run<T>( CancellationToken stop, Func<T> work )
    {
        _slot.Wait( stop );
        try
        {
            return work( );
        }
        finally
        {
            _slot.Release( );
        }
    }

    internal bool TryRun<T>( CancellationToken stop, TimeSpan wait, Func<T> work, out T? value )
    {
        value = default;
        if ( !_slot.Wait( wait, stop ) )
        {
            return false;
        }

        try
        {
            value = work( );

            return true;
        }
        finally
        {
            _slot.Release( );
        }
    }
}
