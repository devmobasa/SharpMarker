using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Host transition policy. Workspace and system notifications queue in order; epochs guard intentions and completions, never discard ordered
/// sleep/wake signals. Visibility remains owned by the panel. The coordinator owns its source and subscription until disposal.
/// </summary>
internal sealed class PreviewLifecycleCoordinator : IDisposable
{
    private readonly IPreviewLifecycleSource? _source;

    private readonly Action<PreviewLifecycleAction> _transition;

    private readonly Action<bool>? _availabilityChanged;

    private readonly Action? _applicationDeactivated;

    private IActivatableLifetime? _applicationLifetime;

    private bool _machineAsleep;

    private bool _displaysAsleep;

    private bool _sessionInactive;

    private bool _disposed;

    internal PreviewLifecycleCoordinator( IPreviewLifecycleSource? source, Action<PreviewLifecycleAction> transition,
        Action<bool>? availabilityChanged = null, Action? applicationDeactivated = null )
    {
        _source = source;
        _transition = transition;
        _availabilityChanged = availabilityChanged;
        _applicationDeactivated = applicationDeactivated;
        if ( source is not null )
        {
            source.Changed += Post;
        }
    }

    internal long Epoch { get; private set; }

    internal void WatchApplication( Window controls, Window overlay, PreviewSessionLinks links )
    {
        links.ReadShowingEpoch = ( ) => CanShow && overlay.IsVisible ? Epoch : null;
        _applicationLifetime = Application.Current?.TryGetFeature( typeof( IActivatableLifetime ) ) as IActivatableLifetime;
        if ( _applicationLifetime is not null )
        {
            _applicationLifetime.Deactivated += ApplicationDeactivated;
        }

        if ( OperatingSystem.IsWindows( ) )
        {
            Win32Properties.AddWndProcHookCallback( controls, ObserveApplicationMessage );
            Win32Properties.AddWndProcHookCallback( overlay, ObserveApplicationMessage );
        }
    }

    internal bool CanShow => !_disposed && !_machineAsleep && !_displaysAsleep && !_sessionInactive;

    internal bool IsCurrent( long epoch ) => !_disposed && Epoch == epoch;

    internal void Invalidate( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        Epoch++;
    }

    internal void Handle( PreviewLifecycleSignal signal )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        switch ( signal )
        {
            case PreviewLifecycleSignal.MachineSleep:
                SetUnavailable( ref _machineAsleep, true );

                break;
            case PreviewLifecycleSignal.MachineWake:
                SetUnavailable( ref _machineAsleep, false );

                break;
            case PreviewLifecycleSignal.DisplaysSleep:
                SetUnavailable( ref _displaysAsleep, true );

                break;
            case PreviewLifecycleSignal.DisplaysWake:
                SetUnavailable( ref _displaysAsleep, false );

                break;
            case PreviewLifecycleSignal.SessionInactive:
                SetUnavailable( ref _sessionInactive, true );

                break;
            case PreviewLifecycleSignal.SessionActive:
                SetUnavailable( ref _sessionInactive, false );

                break;
            case PreviewLifecycleSignal.SpaceChanged:
                Invalidate( );
                _transition( PreviewLifecycleAction.CancelSpaceContact );

                break;
            case PreviewLifecycleSignal.FocusLost:
                // A native file dialog can take focus during Open; losing focus does not revoke that reveal intention.
                _transition( PreviewLifecycleAction.CancelContact );

                break;
            case PreviewLifecycleSignal.ApplicationDeactivated:
                _applicationDeactivated?.Invoke( );

                break;
        }
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        Invalidate( );
        if ( _applicationLifetime is not null )
        {
            _applicationLifetime.Deactivated -= ApplicationDeactivated;
        }

        if ( _source is not null )
        {
            _source.Changed -= Post;
            _source.Dispose( );
        }
    }

    private void Post( PreviewLifecycleSignal signal ) => Dispatcher.UIThread.Post( ( ) => Handle( signal ) );

    private void ApplicationDeactivated( object? sender, ActivatedEventArgs args )
    {
        if ( args.Kind == ActivationKind.Background )
        {
            Handle( PreviewLifecycleSignal.ApplicationDeactivated );
        }
    }

    private nint ObserveApplicationMessage( nint hwnd, uint message, nint wParam, nint lParam, ref bool handled )
    {
        if ( message == ActivateApplicationMessage && wParam == 0 )
        {
            Handle( PreviewLifecycleSignal.ApplicationDeactivated );
        }

        return 0;
    }

    private const uint ActivateApplicationMessage = 0x001C; // WM_ACTIVATEAPP

    private void SetUnavailable( ref bool unavailable, bool value )
    {
        if ( unavailable == value )
        {
            // Availability still refreshes a host that started observing after the matching suspension.
            if ( !value )
            {
                _availabilityChanged?.Invoke( false );
            }

            return;
        }

        unavailable = value;
        Invalidate( );
        if ( value )
        {
            _transition( PreviewLifecycleAction.Hide );
        }

        _availabilityChanged?.Invoke( value );
    }
}
