using Avalonia.Controls;

namespace SharpMarker.DesktopPreview;

/// <summary>What the return to Draw asks of the panel that shows the overlay. Every member is read or called on the owner thread.</summary>
internal interface IPreviewForegroundReturnHost
{
    /// <summary>Whether the overlay passes clicks to other apps, as Pass through does while no drawing shortcut takes the keyboard.</summary>
    bool PassesClicks { get; }

    bool Quitting { get; }

    /// <summary>Whether a capture or chooser is using the screen.</summary>
    bool Acquiring { get; }

    /// <summary>Whether a reveal that started at <paramref name="epoch"/> may continue.</summary>
    bool CanContinueReveal( long epoch );

    /// <summary>Draws for an F6 press, unless a Draw is pending, a shortcut is being recorded or ink may not show now.</summary>
    void ReturnToDraw( );

    /// <summary>
    /// Goes back to Pass through, or hides ink, when the canvas did not get or keep the foreground; the notice starts with
    /// <paramref name="reason"/>.
    /// </summary>
    void RestorePassthroughAfterFailedReturn( string reason );
}

/// <summary>
/// The way back from Pass through to Draw on Windows: the temporary F6 registration that exists only while the overlay passes clicks
/// through, and the foreground that the drawing canvas must take, and keep, until drawing is ready.
/// </summary>
internal sealed class PreviewForegroundReturn
{
    private readonly IPreviewForegroundReturnHost _host;

    private readonly PreviewTemporaryShortcutRegister? _registerTemporaryF6;

    private readonly Window _overlay;

    private readonly IPreviewDisplays _displayHost;

    private readonly PreviewLifecycleCoordinator _lifecycle;

    private readonly bool _windowed;

    private IPreviewShortcutRegistration? _temporaryF6;

    private int? _temporaryF6Error;

    private bool _returningToDraw;

    private bool _returnForegroundLost;

    internal PreviewForegroundReturn( IPreviewForegroundReturnHost host, PreviewTemporaryShortcutRegister? registerTemporaryF6, Window overlay,
        IPreviewDisplays displayHost, PreviewLifecycleCoordinator lifecycle, bool windowed )
    {
        _host = host;
        _registerTemporaryF6 = registerTemporaryF6;
        _overlay = overlay;
        _displayHost = displayHost;
        _lifecycle = lifecycle;
        _windowed = windowed;
    }

    /// <summary>Whether F6 can return to Draw while the overlay passes clicks through.</summary>
    internal bool TwoWayF6 => _registerTemporaryF6 is not null;

    internal bool HasTemporaryF6 => _temporaryF6 is not null;

    /// <summary>The status of the last F6 registration that failed while the overlay passes clicks through.</summary>
    internal int? TemporaryF6Error => _temporaryF6Error;

    /// <summary>Whether a return to Draw holds the foreground while drawing becomes ready.</summary>
    internal bool Returning => _returningToDraw;

    internal bool RequiresForegroundForReturn => !_windowed && _displayHost.RequiresForegroundForReturn;

    internal bool IsNativeClickThrough => _overlay.IsVisible && _host.PassesClicks && _displayHost.IsClickThrough( _overlay );

    internal bool ArmTemporaryF6( )
    {
        if ( _registerTemporaryF6 is null || _temporaryF6 is not null || _temporaryF6Error is not null ||
             !_overlay.IsVisible || !_host.PassesClicks || !_lifecycle.CanShow || _host.Acquiring || _host.Quitting )
        {
            return false;
        }

        _temporaryF6 = _registerTemporaryF6( PressTemporaryF6, out var status );
        if ( _temporaryF6 is null )
        {
            _temporaryF6Error = status;
        }

        // Refresh the return instruction for either a successful registration or a conflict.
        return true;
    }

    /// <summary>Arms F6 again once the overlay passes clicks through natively; answers whether the return instruction changed.</summary>
    internal bool TryRearmTemporaryF6( ) => _registerTemporaryF6 is not null && _temporaryF6 is null && IsNativeClickThrough && ArmTemporaryF6( );

    internal void KeepF6OnlyWhileClickThrough( )
    {
        if ( !IsNativeClickThrough )
        {
            DisarmTemporaryF6( );
        }
    }

    internal void ReleaseTemporaryF6( )
    {
        _temporaryF6Error = null;
        DisarmTemporaryF6( );
    }

    private void DisarmTemporaryF6( )
    {
        var registration = _temporaryF6;
        _temporaryF6 = null;
        registration?.Dispose( );
    }

    private void PressTemporaryF6( )
    {
        if ( _temporaryF6 is not null && IsNativeClickThrough )
        {
            _host.ReturnToDraw( );
        }
    }

    internal bool TryBeginForegroundReturn( )
    {
        ReleaseTemporaryF6( );
        var epoch = _lifecycle.Epoch;
        var granted = _displayHost.TryTakeForeground( _overlay );
        if ( !_host.CanContinueReveal( epoch ) )
        {
            return false;
        }

        if ( !granted )
        {
            _host.RestorePassthroughAfterFailedReturn( "Windows did not give the drawing canvas foreground focus." );

            return false;
        }

        _returningToDraw = true;
        _returnForegroundLost = false;

        return true;
    }

    internal bool CheckReturnForeground( )
    {
        if ( !_returningToDraw || !_returnForegroundLost && _displayHost.OwnsForeground( _overlay ) )
        {
            return true;
        }

        _host.RestorePassthroughAfterFailedReturn( "The drawing canvas lost foreground focus." );

        return false;
    }

    /// <summary>Records that the canvas lost the foreground during a return; answers whether a return was under way.</summary>
    internal bool LoseForeground( )
    {
        if ( !_returningToDraw || _displayHost.OwnsForeground( _overlay ) )
        {
            return false;
        }

        _returnForegroundLost = true;

        return true;
    }

    /// <summary>Ends the return once drawing takes input; answers whether one was under way.</summary>
    internal bool EndReturn( )
    {
        var returned = _returningToDraw;
        _returningToDraw = false;

        return returned;
    }

    internal void CancelReturn( ) => _returningToDraw = false;
}
