using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal interface IMacWorkspaceNotifications : IDisposable
{
    void Register( Action<PreviewLifecycleSignal> publish );
}

internal sealed class MacWorkspaceLifecycleSource : IPreviewLifecycleSource
{
    private readonly IMacWorkspaceNotifications _notifications;

    private int _disposed;

    internal MacWorkspaceLifecycleSource( IMacWorkspaceNotifications notifications )
    {
        ArgumentNullException.ThrowIfNull( notifications );

        Dispatcher.UIThread.VerifyAccess( );
        _notifications = notifications;

        try
        {
            notifications.Register( Publish );
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    public event Action<PreviewLifecycleSignal> Changed = delegate { };

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( Interlocked.Exchange( ref _disposed, 1 ) != 0 )
        {
            return;
        }

        _notifications.Dispose( );
    }

    private void Publish( PreviewLifecycleSignal signal )
    {
        if ( Volatile.Read( ref _disposed ) == 0 )
        {
            // The coordinator subscriber only posts this enum to the owner; no native payload escapes this callback.
            Changed( signal );
        }
    }
}
