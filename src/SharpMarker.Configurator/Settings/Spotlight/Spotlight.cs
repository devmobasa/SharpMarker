using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SharpMarker.Configurator;

/// <summary>
/// One window's spotlight. Showing it on a row dims the rest of the window and raises the row; it arrives, holds and fades on its clock.
/// Any pointer press, key or wheel scroll in the window ends it at once, and so does the row leaving the window, as a page change or a
/// rebuild does. Edits come from those same presses and keys. With reduced motion the row keeps a still outline until input ends it.
/// </summary>
internal sealed class Spotlight
{
    private readonly TopLevel _top;

    private readonly ISpotlightClock _clock;

    private readonly SpotlightLayer _layer = new( );

    private IDisposable? _ticks;

    private TimeSpan _start;

    private bool _still;

    internal Spotlight( TopLevel top, ISpotlightClock clock )
    {
        _top = top;
        _clock = clock;
    }

    /// <summary>The row the spotlight shows, or null when it has ended.</summary>
    internal Control? Target => _layer.Target;

    internal SpotlightPhase Phase { get; private set; }

    /// <summary>Whether the desktop asks for reduced motion; it applies from the next spotlight.</summary>
    internal bool ReducedMotion { get; set; }

    /// <summary>The layer that draws the spotlight, for checks of what it covers.</summary>
    internal SpotlightLayer Layer => _layer;

    /// <summary>Spotlights <paramref name="row"/>, ending any spotlight already showing. A row outside a window shows nothing.</summary>
    internal void Show( Control row )
    {
        End( );

        if ( OverlayLayer.GetOverlayLayer( row ) is not { } overlay )
        {
            return;
        }

        _still = ReducedMotion;
        _start = _clock.Now;
        Phase = SpotlightTimeline.Phase( TimeSpan.Zero, _still );
        _layer.Opacity = SpotlightTimeline.Strength( TimeSpan.Zero, _still );
        _layer.Show( row, _still );
        Attach( overlay );
        Listen( row );

        if ( !_still )
        {
            _ticks = _clock.Ticks( Advance );
        }
    }

    /// <summary>Ends the spotlight at once; nothing happens when none shows.</summary>
    internal void End( )
    {
        if ( _layer.Target is not { } row )
        {
            return;
        }

        _ticks?.Dispose( );
        _ticks = null;
        StopListening( row );
        _layer.Hide( );

        if ( _layer.Parent is Panel overlay )
        {
            overlay.Children.Remove( _layer );
        }

        Phase = SpotlightPhase.Ended;
    }

    private void Advance( )
    {
        var elapsed = _clock.Now - _start;
        Phase = SpotlightTimeline.Phase( elapsed, _still );
        if ( Phase == SpotlightPhase.Ended )
        {
            End( );

            return;
        }

        _layer.Opacity = SpotlightTimeline.Strength( elapsed, _still );
    }

    private void Attach( Panel overlay )
    {
        if ( _layer.Parent is null )
        {
            overlay.Children.Add( _layer );
        }
    }

    private void Listen( Control row )
    {
        _top.AddHandler( InputElement.PointerPressedEvent, OnInput, RoutingStrategies.Tunnel, handledEventsToo: true );
        _top.AddHandler( InputElement.KeyDownEvent, OnInput, RoutingStrategies.Tunnel, handledEventsToo: true );
        _top.AddHandler( InputElement.PointerWheelChangedEvent, OnInput, RoutingStrategies.Tunnel, handledEventsToo: true );
        row.DetachedFromVisualTree += OnRowDetached;
    }

    private void StopListening( Control row )
    {
        _top.RemoveHandler( InputElement.PointerPressedEvent, OnInput );
        _top.RemoveHandler( InputElement.KeyDownEvent, OnInput );
        _top.RemoveHandler( InputElement.PointerWheelChangedEvent, OnInput );
        row.DetachedFromVisualTree -= OnRowDetached;
    }

    private void OnInput( object? sender, RoutedEventArgs args ) => End( );

    private void OnRowDetached( object? sender, Avalonia.VisualTreeAttachmentEventArgs args ) => End( );
}
