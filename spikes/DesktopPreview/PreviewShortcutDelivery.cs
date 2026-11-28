using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

/// <summary>Managed delivery lifetime; tests never register a native shortcut.</summary>
internal sealed class PreviewShortcutDelivery( Action toggle, Action<Action> post, Action? release = null ) : IDisposable
{
    private DeliveryEpoch _epoch = new( 0, 0 );

    private bool _pressed;

    private bool _disposed;

    private bool _deliveringPress;

    private bool _requiresRelease;

    internal void Post( bool pressed )
    {
        var epoch = Volatile.Read( ref _epoch );
        post( ( ) => Handle( pressed, epoch ) );
    }

    internal void Reset( )
    {
        Dispatcher.UIThread.VerifyAccess( );

        var epoch = _epoch;
        Volatile.Write( ref _epoch, epoch with { Press = epoch.Press + 1 } );
        // A cancelled hold still consumes repeats until its release; toggles retain their existing reset policy.
        _pressed = _requiresRelease || _deliveringPress || release is not null && _pressed;
    }

    internal void ResetForLifecycle( bool held )
    {
        Dispatcher.UIThread.VerifyAccess( );

        var epoch = _epoch;
        Volatile.Write( ref _epoch, new( epoch.Press + 1, epoch.Lifecycle + 1 ) );
        _requiresRelease = held;
        _pressed = held;
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        _disposed = true;
        Reset( );
    }

    private void Handle( bool pressed, DeliveryEpoch epoch )
    {
        Dispatcher.UIThread.VerifyAccess( );

        // A toggle's own release is valid; a release from before suspension cannot unlatch a fresh press.
        if ( !IsCurrentDelivery( pressed, epoch ) )
        {
            return;
        }

        if ( !pressed )
        {
            _requiresRelease = false;
        }

        var wasPressed = _pressed;
        _pressed = pressed;
        if ( !pressed && wasPressed )
        {
            release?.Invoke( );
        }

        if ( pressed && !wasPressed )
        {
            _deliveringPress = true;

            try
            {
                toggle( );
            }
            finally
            {
                _deliveringPress = false;
            }
        }
    }

    private bool IsCurrentDelivery( bool pressed, DeliveryEpoch epoch ) =>
        !_disposed && epoch.Lifecycle == _epoch.Lifecycle && (!pressed || epoch.Press == _epoch.Press);

    private sealed record DeliveryEpoch( long Press, long Lifecycle );
}
