using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Who keeps the toolbar monitor's desktop frozen. The frozen pixels stay while one of them holds them.</summary>
[Flags]
internal enum FreezeHolders
{
    None = 0,

    /// <summary>The user froze the screen, or this monitor, for this showing.</summary>
    User = 1,

    /// <summary>The view is zoomed in past 100%.</summary>
    Zoom = 2,

    /// <summary>The region picker is open over the frozen pixels.</summary>
    Picker = 4,

    /// <summary>
    /// A blur or pixelate redaction over the live desktop reads the pixels: one on the shown page or, for a freeze of every monitor, on a page
    /// another monitor keeps.
    /// </summary>
    Blur = 8,

    /// <summary>A two-finger view gesture keeps its pixels through 100% until it ends.</summary>
    Touch = 16,

    All = User | Zoom | Picker | Blur | Touch
}

/// <summary>The user's own hold on the freeze: none, every monitor taking part, or the toolbar's monitor alone.</summary>
internal enum UserFreeze
{
    None, EveryMonitor, OneMonitor
}

/// <summary>What happens to the user's hold on the freeze.</summary>
internal enum UserFreezeEvent
{
    /// <summary>Freeze screen: every monitor taking part, or the one there is.</summary>
    HeldEveryMonitor,

    /// <summary>Freeze this monitor while several take part: the others stay live.</summary>
    HeldOneMonitor,

    /// <summary>A blur on a live monitor froze every monitor, each into a tile of its own.</summary>
    Widened,

    /// <summary>The hold ended: Go live, a scene change, a hide, a resize, a failed or timed-out capture, or a zoom left with nothing to keep.</summary>
    Released
}

/// <summary>
/// The desktop freeze's one owner. The frozen pixels are the viewport's, as the frame draws them; the user's hold is kept here; the picker's
/// claim is its session's; a capture on its way is the zoom freeze operation. Whether the freeze is still wanted is one question,
/// <see cref="IsHeld"/>, which each caller asks of the holders it means.
/// </summary>
internal sealed partial class DesktopFreeze( AppState state )
{
    /// <summary>
    /// A two-finger view gesture's lease of the view, which holds the pixels it shows through 100%; <see cref="TouchViewGesture"/> alone
    /// assigns it.
    /// </summary>
    internal TouchView Touch { get; set; } = TouchView.Inactive;

    internal bool HeldByTouch => Touch is TouchView.Holding;

    /// <summary>The capture on its way for the user's hold, a zoom or the picker, which touch shares while the user's freeze waits for it.</summary>
    internal OperationId? PendingCapture => state.Operations.LiveIn( OperationSlot.ZoomFreeze );

    /// <summary>The user's own hold. <see cref="Change"/> is its only writer.</summary>
    private UserFreeze _user;

    /// <summary>The view a command or wheel zoom replaced while its first live-desktop capture is pending.</summary>
    private Viewport? _beforeZoom;

    /// <summary>Whether the shown page's blurs need the freeze, remembered per scene value, since the zoom pill asks on every frame.</summary>
    private (Scene? Scene, Backdrop? Backdrop, bool Holds) _blurHere;

    /// <summary>Whether a page another monitor keeps needs the freeze, remembered per document, since the zoom pill asks on every frame.</summary>
    private (Document? Document, Scene? Active, bool Holds) _blurElsewhere;

    /// <summary>The user explicitly holds the desktop freeze for this showing. It never enters the session.</summary>
    internal bool HeldByUser => _user != UserFreeze.None;

    /// <summary>
    /// The user froze only the toolbar's monitor, with Freeze this monitor, while several monitors take part: the others stay live, and the
    /// toolbar stays until the freeze ends, as with a zoom. It ends with the hold, or once a blur on a live monitor freezes every monitor.
    /// </summary>
    internal bool OfOneMonitor => _user == UserFreeze.OneMonitor;

    /// <summary>A capture of the desktop is on its way for the user's hold, a zoom or the picker.</summary>
    internal bool Capturing => state.Operations.IsBusy( OperationSlot.ZoomFreeze );

    /// <summary>A user hold, zoom or question waits without pixels after its capture ended.</summary>
    internal bool IsCaptureStranded => state.Viewport.Frozen is null && !Capturing &&
        (HeldByUser || _beforeZoom is not null || state.Surfaces.Contains( ScreenQuestion.Surface ));

    /// <summary>The desktop shows frozen, held by the user or a blur or pixelate redaction.</summary>
    private bool FrozenForBlur => state.Viewport.Frozen is not null && IsHeld( FreezeHolders.User | FreezeHolders.Blur );

    /// <summary>The Frozen chip shows, as <c>overlay.showFrozenBadge</c> asks, while the user or a blur holds the frozen desktop.</summary>
    internal bool ChipVisible => state.Config.Overlay.ShowFrozenBadge && FrozenForBlur;

    /// <summary>The only transition of the user's hold. An event that does not apply in a state leaves the state as it is.</summary>
    internal static UserFreeze After( UserFreeze hold, UserFreezeEvent change ) => (hold, change) switch
    {
        (_, UserFreezeEvent.HeldEveryMonitor ) => UserFreeze.EveryMonitor,
        (_, UserFreezeEvent.HeldOneMonitor ) => UserFreeze.OneMonitor,
        (UserFreeze.OneMonitor, UserFreezeEvent.Widened ) => UserFreeze.EveryMonitor,
        (_, UserFreezeEvent.Released ) => UserFreeze.None,
        _ => hold
    };

    private void Change( UserFreezeEvent change ) => _user = After( _user, change );

    /// <summary>
    /// Whether any of <paramref name="among"/> holds the freeze. The user, the zoom and the picker are asked first; a blur is asked last, as
    /// it reads the page.
    /// </summary>
    internal bool IsHeld( FreezeHolders among )
    {
        if ( (among & FreezeHolders.Touch) != 0 && HeldByTouch )
        {
            return true;
        }

        if ( (among & FreezeHolders.User) != 0 && HeldByUser )
        {
            return true;
        }

        if ( (among & FreezeHolders.Zoom) != 0 && state.Viewport.Zoom > 1 )
        {
            return true;
        }

        if ( (among & FreezeHolders.Picker) != 0 && IsHeldByPicker( ) )
        {
            return true;
        }

        return (among & FreezeHolders.Blur) != 0 && IsHeldByBlur( );
    }

    private bool IsHeldByPicker( ) => state.Surfaces.Contains( RegionPickerSurface.SurfaceId ) || state.Surfaces.Contains( ScreenQuestion.Surface );

    /// <summary>The user froze every monitor taking part, or with <paramref name="oneMonitor"/> only the toolbar's.</summary>
    internal void Hold( bool oneMonitor ) => Change( oneMonitor ? UserFreezeEvent.HeldOneMonitor : UserFreezeEvent.HeldEveryMonitor );

    /// <summary>A blur on a live monitor froze every monitor: a hold of the toolbar's monitor alone now holds them all.</summary>
    internal void CoverEveryMonitor( ) => Change( UserFreezeEvent.Widened );

    /// <summary>Ends the user's hold and its notice without replacing a newer scene or failure notice.</summary>
    internal void EndUserHold( )
    {
        Change( UserFreezeEvent.Released );
        if ( state.Notices.Kind == NoticeKind.Freeze )
        {
            state.Notices.Clear( );
        }
    }

    /// <summary>The desktop shows frozen as <paramref name="pixels"/>, or live with none.</summary>
    internal void Show( FrozenBackground? pixels ) => state.Viewport = state.Viewport with { Frozen = pixels };

    internal void Clear( ) => Show( null );

    /// <summary>The first zoom over a live desktop needs pixels; its capture keeps the view it replaces until it answers.</summary>
    internal void RememberZoom( Viewport before )
    {
        if ( before is { Zoom: 1, Frozen: null } && state.Backdrop.IsLive )
        {
            ChangeZoomBefore( before );
        }
    }

    private void ChangeZoomBefore( Viewport? before ) => _beforeZoom = before;

    /// <summary>A capture that ended without pixels returns the previous view; success only releases the snapshot.</summary>
    private void SettleZoom( InteractionRuntime owner )
    {
        if ( _beforeZoom is not { } before )
        {
            return;
        }

        ChangeZoomBefore( null );
        if ( state.Viewport is { Zoom: > 1, Frozen: null } )
        {
            owner.ChangeView( before );
        }
    }

    /// <summary>
    /// The frozen desktop returns to the live one once nothing holds it. Its pixels leave memory with the next freeze change or when the overlay
    /// hides.
    /// </summary>
    internal void ReleaseUnheld( )
    {
        if ( state.Viewport.Frozen is not null && !IsHeld( FreezeHolders.All ) )
        {
            Clear( );
        }
    }

    /// <summary>Cancels a capture still on its way, whose late result is then rejected.</summary>
    internal ImmutableArray<OperationId> CancelCapture( )
    {
        ChangeZoomBefore( null );

        return state.Operations.Cancel( OperationSlot.ZoomFreeze );
    }

    /// <summary>Every holder lets go at once, as a scene change or a hide asks: the user's hold ends, the pixels go and a capture is canceled.</summary>
    internal ImmutableArray<OperationId> End( )
    {
        EndUserHold( );
        Clear( );

        return CancelCapture( );
    }

    /// <summary>
    /// A blur or pixelate redaction keeps the freeze at any zoom: one on the shown page or, for a freeze of every monitor, on a page another
    /// monitor keeps.
    /// </summary>
    private bool IsHeldByBlur( )
    {
        var scene = state.Scene;
        var backdrop = state.Backdrop;
        if ( !ReferenceEquals( _blurHere.Scene, scene ) || _blurHere.Backdrop != backdrop )
        {
            _blurHere = (scene, backdrop, backdrop.IsLive && HasVisualOnlyRedaction( scene ));
        }

        return _blurHere.Holds || IsHeldElsewhere( );
    }

    private static bool HasVisualOnlyRedaction( Scene scene )
    {
        foreach ( var shape in scene.Shapes )
        {
            if ( RedactionKind.VisualOnlyMode( shape ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A freeze of every monitor also holds while a page another monitor keeps of its own has a blur or pixelate redaction over the live
    /// desktop: that monitor shows its tile under the blur, though the toolbar's monitor shows another page.
    /// </summary>
    private bool IsHeldElsewhere( )
    {
        if ( state.Viewport.Frozen is not { Tiles.IsEmpty: false } )
        {
            return false;
        }

        var document = state.Session.Document;
        var active = state.Scene;
        if ( !ReferenceEquals( _blurElsewhere.Document, document ) || !ReferenceEquals( _blurElsewhere.Active, active ) )
        {
            var holds = state.Session.ViewPages.Values.Any( page => page != active.Id && IsBlurredOverTheDesktop( document, page ) );
            _blurElsewhere = (document, active, holds);
        }

        return _blurElsewhere.Holds;
    }

    private static bool IsBlurredOverTheDesktop( Document document, SceneId page ) =>
        document.Scenes.FirstOrDefault( scene => scene.Id == page ) is { } scene &&
        document.BackdropOf( scene ).IsLive &&
        scene.Shapes.Any( shape => RedactionKind.VisualOnlyMode( shape ) is not null );
}
