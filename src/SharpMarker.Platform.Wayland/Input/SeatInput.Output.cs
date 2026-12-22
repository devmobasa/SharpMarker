using global::Wayland;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    private Point2? LocatePinch( WlSurface surface ) =>
        AcceptsInput && !HasContact && surface == _surface.Surface ? Mouse.PositionOn( surface ) : null;

    /// <summary>Keeps the seat's keymap but forgets input and IME ownership of the retired surface.</summary>
    internal void ReplaceSurface( OverlaySurface surface )
    {
        Keyboard.StopRepeat( );
        _pinch.Cancel( );
        CancelTouch( );
        _tablet?.Dispose( );
        _tablet = null;
        _tabletSeat = null;
        _surface = surface;
        Keyboard.ReplaceSurface( surface );
        Fingers.CoordinatesChanged( );
        Mouse.Reset( );
        Take( new( ContactStep.MouseLost ) );
        _lastPosition = null;
        RebindTablet( );
    }

    /// <summary>
    /// Where each of the overlay's surfaces sits relative to the one with the keyboard, in logical pixels, or null for a surface that is not
    /// the overlay's. Null on one monitor, where only the keyboard's surface is the overlay's.
    /// </summary>
    private Func<WlSurface, Vector2?>? _places;

    internal bool IsAcross => _places is not null;

    /// <summary>
    /// The overlay covers several monitors: <paramref name="places"/> says where each of its surfaces is, and <paramref name="pressesElsewhere"/>
    /// whether a press of a button on one of the other surfaces may act now.
    /// </summary>
    internal void UsePlaces( Func<WlSurface, Vector2?> places, Func<WlSurface, MouseButton, bool> pressesElsewhere,
        Func<Point2, Point2, Point2?> pageEdge, Func<WlSurface, Vector2?>? placePenPress = null )
    {
        _places = places;
        _pressesElsewhere = pressesElsewhere;
        _pageEdge = pageEdge;
        _placePenPress = placePenPress;
    }

    /// <summary>Where a move between two points reaches a monitor that shows another page, where a held stroke ends, or none.</summary>
    private Func<Point2, Point2, Point2?>? _pageEdge;

    internal Point2? PageEdge( Point2 from, Point2 to ) => _pageEdge?.Invoke( from, to );

    /// <summary>Where a finger's or pen's contact, moving from its last sample to <paramref name="next"/>, reaches another page, or none.</summary>
    private Point2? PageEdgeBefore( Point2 next ) => _lastPosition is { } from ? PageEdge( from, next ) : null;

    /// <summary>Whether a press of a button on another of the overlay's surfaces may act now; while it may not, the press goes nowhere.</summary>
    private Func<WlSurface, MouseButton, bool>? _pressesElsewhere;

    /// <summary>Completes a fresh pen press's toolbar move on the owner thread, before that frame is dispatched.</summary>
    private Func<WlSurface, Vector2?>? _placePenPress;

    /// <summary>
    /// The toolbar stays on its monitor, so a finger or pen on another of the overlay's monitors draws there at once where a stroke may;
    /// otherwise it brings the toolbar there, and touch and tablets work on the toolbar's monitor.
    /// </summary>
    internal bool KeepsToolbar { get; set; }

    /// <summary>
    /// Places a finger or pen arriving on <paramref name="surface"/> relative to the toolbar's surface: there on its own, at that surface's
    /// place on another monitor where the toolbar stays and a stroke may act, and nowhere otherwise, when another monitor asks for the
    /// toolbar to come.
    /// </summary>
    /// <param name="pressed">A finger or a pen's tip touched; a pen only came near, which never ends a zoom or freeze to bring the toolbar.</param>
    private Vector2? PlaceContact( WlSurface surface, bool pressed )
    {
        var admitted = AdmittedPlace( surface );
        if ( admitted is null && PlaceOf( surface ) is not null )
        {
            NotePressElsewhere( surface, pressed );
        }

        return admitted;
    }

    /// <summary>
    /// Where a finger or pen on <paramref name="surface"/> acts, relative to the toolbar's surface, or null where it may not, without asking
    /// for the toolbar.
    /// </summary>
    private Vector2? AdmittedPlace( WlSurface surface )
    {
        if ( surface == _surface.Surface )
        {
            return default( Vector2 );
        }

        if ( PlaceOf( surface ) is not { } place || !KeepsToolbar )
        {
            return null;
        }

        return _pressesElsewhere?.Invoke( surface, MouseButton.Left ) == true ? place : null;
    }

    /// <summary>The surface a refused contact was on, and whether it touched rather than only came near, until the display owner takes it.</summary>
    private (WlSurface Surface, bool Touched)? _pressedElsewhere;

    /// <summary>
    /// The surface of a press that went nowhere because something was open on the toolbar's monitor, once, and whether it touched there or
    /// a pen only came near. Hover cannot move the toolbar while any contact owns the seat.
    /// A suppressed hover stays pending until the contact ends, then follows only if a live tool still hovers over that surface.
    /// </summary>
    internal (WlSurface Surface, bool Touched)? TakePressedElsewhere( )
    {
        if ( _pressedElsewhere is not { } pressed || !pressed.Touched && HasContact )
        {
            return null;
        }

        _pressedElsewhere = null;
        if ( !pressed.Touched && _tablet?.HasHoverOn( pressed.Surface ) != true )
        {
            return null;
        }

        return pressed;
    }

    internal void NotePressElsewhere( WlSurface surface, bool touched ) => _pressedElsewhere = (surface, touched);

    internal bool IsPressElsewhereRefused( WlSurface surface, MouseButton button ) =>
        surface != _surface.Surface && _pressesElsewhere is { } elsewhere && !elsewhere( surface, button );

    internal Vector2? PlaceOf( WlSurface surface )
    {
        if ( _places is not null )
        {
            return _places( surface );
        }

        return surface == _surface.Surface ? default( Vector2 ) : null;
    }

    /// <summary>A pen near one of the overlay's surfaces is placed again relative to the toolbar's new one, as if it had just come near.</summary>
    private void PlaceTabletToolsAgain( )
    {
        if ( _tablet is null )
        {
            return;
        }

        foreach ( var tool in _tablet.Tools )
        {
            tool.PlaceAgain( );
        }
    }

    /// <summary>
    /// The keyboard, text input, touch and tablets move to another of the overlay's surfaces, which the toolbar now uses; the pointer stays
    /// where it is, and its position is given again relative to the new surface.
    /// </summary>
    /// <param name="preserveTouchSequence">The previous surface remains an overlay mirror, so physical fingers and quarantine survive.</param>
    internal void Activate( OverlaySurface surface, bool preserveTouchSequence = false )
    {
        Keyboard.StopRepeat( );
        // A monitor retarget keeps the old surface and its physical fingers; a retired surface ends them.
        CancelTouch( preserve: preserveTouchSequence );
        _surface = surface;
        Fingers.CoordinatesChanged( );
        Keyboard.Activate( surface );
        RebindTablet( );
        Mouse.PlaceAgain( );
        PlaceTabletToolsAgain( );
    }
}
