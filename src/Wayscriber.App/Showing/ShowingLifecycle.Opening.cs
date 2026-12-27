using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Wayscriber.Config;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Commands;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Platform.Wayland;
using Wayscriber.Services;

namespace Wayscriber.App;

internal sealed partial class ShowingLifecycle
{
    /// <summary>Roles the first showing across several monitors filled in, saved once that showing has started.</summary>
    private MonitorsConfig? _filledMonitors;

    private void ShowOverlay( )
    {
        if ( !_controller.QuestionChipOnly && TryRefuseBusyShowing( ) )
        {
            return;
        }

        // Finding the monitor counts towards the show, as the user waits for it too.
        _performance.Showing( );

        // A daemon opens on the monitor the user is on now, not the one that had focus when it started.
        if ( _daemonMode )
        {
            if ( _hooks.Display?.IsLost == true )
            {
                _hooks.Notices.DisplayEnded( );
                Stop( );

                return;
            }

            _output = _host.Config.Overlay.PreferredOutput;
            if ( _output is null )
            {
                BeginOutputLookup( );

                return;
            }
        }

        CreateOverlay( );
    }

    private void CreateOverlay( )
    {
        // An overlay made for a showing that refuses it would stay mapped with no owner, so the state is checked before it is made.
        if ( !CanTakeOverlay( ) )
        {
            throw new InvalidOperationException( $"A showing cannot take a new overlay while {Current.GetType( ).Name}." );
        }

        // These modes belong to this showing, including the time spent finding its output.
        var frozen = _pending.Frozen || _launch.FreezeOnShow;
        var passthrough = _pending.Passthrough;
        _pending = _pending with { Frozen = false, Passthrough = false };

        var overlay = _createOverlay( CreateOverlayOptions( ), _output, _pending.ActivationToken );
        Transition( new ShowingEvent.OverlayCreated( overlay, passthrough ) );

        SaveFilledMonitors( );
        overlay.FrameDrawn = _performance.Record;

        _controller.DirectCapture = overlay.DesktopCaptureBackends.Count > 0;
        _controller.PassthroughSupported = overlay.SupportsPassthrough;
        _pending = _pending with { ActivationToken = null };
        ScheduleOpening( frozen );
    }

    /// <summary>
    /// Whether the showing takes a new overlay, as <see cref="ShowingState.After"/> takes <c>OverlayCreated</c>: it holds none and waits for
    /// no lookup.
    /// </summary>
    private bool CanTakeOverlay( ) => Current is ShowingState.Hidden or ShowingState.ShowQueued or ShowingState.HideQueued { Runtime: null };

    /// <summary>
    /// Opens every showing as its first frame is about to be drawn, once sizing has reset the viewport. A startup mode still waiting for the
    /// first activation is applied first, so what follows is decided against the scene the overlay will show, and a launch's first showing
    /// says what its restored session brought back. A preferred monitor that is not connected is told too. Then:
    /// <list type="bullet">
    /// <item>Opening frozen starts the explicit freeze, whose suppression makes that frame the transparent capture frame: the overlay maps
    /// unseen, and the first frame shown already holds the frozen desktop. A resize before then drops the freeze with the old viewport, so it
    /// starts again at the new size.</item>
    /// <item>Passthrough, as <c>--passthrough</c> asked or later requests changed it, is decided once; a board or a compositor without
    /// layer-shell refuses it with a notice.</item>
    /// </list>
    /// A freeze or passthrough the controller refuses leaves the overlay as usual, with its notice. After the drawing request, queued opening
    /// commands and interface-font check, current held failures take a toast only if it is free then; otherwise they use the status line.
    /// An opening that hides or stops leaves those failures pending for the next showing.
    /// </summary>
    private void ScheduleOpening( bool frozen ) => Overlay!.BeforeShown( ( ) =>
    {
        if ( _controller.QuestionChipOnly )
        {
            FinishQuestionChipOpening( );

            return;
        }

        ApplyMode( );
        _controller.ApplyShowAtStart( );
        TryAnnounceRestore( );
        _hooks.Notices.Opening( Overlay?.MissingOutput );

        if ( frozen )
        {
            foreach ( var effect in _controller.Execute( CommandNames.ToggleFreeze )
                         .Effects )
            {
                _host.Effects( effect );
            }
        }

        if ( OpeningPassthrough is { } wanted )
        {
            Transition( new ShowingEvent.OpeningDecided( ) );
            if ( wanted && !_controller.Passthrough )
            {
                _receipts.ObserveCommandRefusal( CommandNames.TogglePassthrough );
                foreach ( var effect in _controller.Execute( CommandNames.TogglePassthrough )
                                     .Effects )
                {
                    _host.Effects( effect );
                }
            }
        }

        Drawing.OpenDrawing( );
        OpenCommands( );
        if ( Stopped || Current is ShowingState.HideQueued )
        {
            return;
        }

        _controller.ReportInterfaceFontCoverage( _containsGlyph );
        if ( State is ShowingState.Open { Finished: false } )
        {
            Transition( new ShowingEvent.OpeningFinished( ) );
            _failures.AnnounceHeld( );
            _hooks.Opened( );
        }

        _host.Run( _controller.BeginOnboardingShowing( ) );
    } );

    private void FinishQuestionChipOpening( )
    {
        if ( Current is ShowingState.Opening )
        {
            Transition( new ShowingEvent.OpeningDecided( ) );
            Transition( new ShowingEvent.OpeningFinished( ) );
        }
    }

    /// <summary>Whether the opening still to run is to turn passthrough on; null once the first frame decided it, or with no overlay.</summary>
    private bool? OpeningPassthrough => Current switch
    {
        ShowingState.Opening opening => opening.Passthrough,
        ShowingState.HideQueued hiding => hiding.Passthrough,
        _ => null
    };

    private void TryShowOverlay( ) => TryShow( ShowOverlay );

    /// <summary>Runs a step that leads to the overlay. When it fails, a daemon tells the desktop why and waits for its next activation.</summary>
    private void TryShow( Action show )
    {
        try
        {
            show( );
        }
        catch ( Exception error ) when ( _daemonMode && !FailureCause.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Overlay show failed; daemon retained for its next activation." );
            _hooks.Notices.Failed( error );
            Hide( );
        }
    }

    /// <summary>
    /// A launch that restored a session says at its first showing how many drawings came back on the live desktop and offers to clear them,
    /// as Wayscriber's launch does. A daemon restores its session long before it shows, and every showing shows what was on screen when it
    /// last hid, so it stays quiet, as the overlays Wayscriber's daemon opens do. Returns whether the notice shows.
    /// </summary>
    private bool TryAnnounceRestore( )
    {
        if ( !_announceRestore )
        {
            return false;
        }

        _announceRestore = false;

        return _controller.AnnounceRestoredDrawings( );
    }

    private void ApplyMode( )
    {
        if ( _startupModeApplied || _mode is not { } mode )
        {
            return;
        }

        // First activation establishes output geometry and acquisition ownership.
        RecordActivation( sessionOwned: false, modeApplied: true );
        _controller.DeferAutomaticTour( );

        foreach ( var effect in _controller.ApplyStart( mode )
                     .Effects )
        {
            _host.Effects( effect );
        }

        Overlay?.RequestFrame( );
    }

    private WaylandRuntimeOptions CreateOverlayOptions( )
    {
        var performance = _host.Config.Performance;
        var fractional = performance.PreferFractionalScaling;
        if ( Environment.GetEnvironmentVariable( LocalNames.WAYSCRIBERFRACTIONALSCALE ) is { } mode )
        {
            fractional = mode != LocalNames.Value0;
        }

        var capture = Environment.GetEnvironmentVariable( WaylandOverlayRuntime.CaptureBackendVariable );
        var fingerDrawing = _host.Config.Touch.FingerDrawing == FingerDrawing.Always ? FingerDrawingMode.Always : FingerDrawingMode.UnlessPenNearby;

        return new( performance.BufferCount, performance.UseFrameCallbacks, performance.LockShmPages, fractional, capture,
            _host.Config.Tablet.IsEnabled, fingerDrawing )
        {
            Arrange = _host.Config.Overlay.UseSeveralMonitors && !_controller.QuestionChipOnly ? ArrangeMonitors : null,
            PagePerMonitor = ( ) => _host.Config.Overlay.PagePerMonitor,
            HoldDrawingKeyboardUnderPointer = DrawingKeyboardPolicy.IsSway( Environment.GetEnvironmentVariable ),
            ScrollPassthrough = _host.Config.Passthrough.ScrollPassthrough
        };
    }

    /// <summary>The monitors a showing covers, from the monitor settings and the connected outputs.</summary>
    private MonitorArrangement? ArrangeMonitors( ImmutableArray<ConnectedMonitor> connected )
    {
        var resolution = ArrangementResolver.Resolve( _host.Config.Overlay.Monitors, connected );
        _filledMonitors = resolution.Filled;
        if ( Overlay is not null )
        {
            SaveFilledMonitors( );
        }

        return resolution.Arrangement;
    }

    private void SaveFilledMonitors( )
    {
        if ( _filledMonitors is not { } filled )
        {
            return;
        }

        _filledMonitors = null;
        _host.Run( _controller.SaveMonitorRoles( _host.Config, filled ) );
    }
}

file static class LocalNames
{
    internal const string WAYSCRIBERFRACTIONALSCALE = "WAYSCRIBER_FRACTIONAL_SCALE";

    internal const string Value0 = "0";
}
