using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

/// <summary>
/// What the showing lifecycle is given beside the owner context: how an overlay is made from its options, output and activation token, the
/// frame performance a showing records, whether a launch's first showing says what its restored session brought back, and the activation
/// token the launch was started with.
/// </summary>
internal sealed record ShowingSetup(
    Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime> CreateOverlay,
    FramePerformanceRing Performance,
    bool AnnounceRestore,
    string? ActivationToken,
    Func<int, bool> ContainsGlyph );

/// <summary>
/// What a showing asks of the rest of the application, at the points it ran before. A hide, once the overlay is gone and what the next
/// showing would have opened with is dropped, hands over to the desktop, the controller, the workers, the session, capture and the image
/// decodes, with whether a showing owned the session; a board chosen in the tray makes the session the one to save; and a show that is
/// refused, fails or opens elsewhere is told through the notices. A daemon also remembers the display it was started on.
/// </summary>
internal sealed record ShowingHooks( Action<bool, bool> Hidden, Action SessionOwned, ShowNotices Notices, Action Opened,
    DisplaySocket? Display, Func<Session, UiText, CancellationToken, Task<RemoteCommandReply>> SaveAndReport,
    Func<QuestionResult.Send, string, UiText, CancellationToken, Task<RemoteCommandReply>>? WriteQuestion = null );

/// <summary>
/// The overlay's showing lifecycle on the owner thread: the requests that show and hide it, the daemon policy that debounces them, the
/// focused-output lookup, the overlay's creation and disposal, what a showing opens with (frozen, passthrough, drawing, queued commands and
/// the activation token), the opening its first frame runs, the startup mode and whether a showing owned the session, and the stop.
/// </summary>
internal sealed partial class ShowingLifecycle(
    OwnerContext context,
    FailureGateway failures,
    CommandReceipts receipts,
    ShowingSetup setup,
    ShowingHooks hooks ) : IOwnerParticipant, IShowingRequests
{
    private readonly InteractionController _controller = context.Controller;

    private readonly OwnerCompletionQueue<OwnerResult> _completions = context.Completions;

    private readonly ILogger _logger = context.Logger;

    private readonly TimeProvider _time = context.Time;

    private readonly LaunchOptions _launch = context.Launch;

    private readonly IOwnerHost _host = context.Host;

    private readonly FailureGateway _failures = failures;

    private readonly CommandReceipts _receipts = receipts;

    private readonly Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime> _createOverlay = setup.CreateOverlay;

    private readonly FramePerformanceRing _performance = setup.Performance;

    private readonly ShowingHooks _hooks = hooks;

    private QuestionRequests? _questions;

    private QuestionRequests Questions => _questions ??= new(
        _controller, _time, ( ) => _completions.Post( new QuestionWake( ) ), _host.Run, SetQuestionShowing, _hooks.WriteQuestion );

    private readonly bool _daemonMode = context.Launch.Daemon;

    private readonly bool _startVisible = context.Launch is { Active: true } or { Freeze: true };

    /// <summary>The board a launch starts on, by its id, from --mode.</summary>
    private readonly string? _mode = context.Launch.Mode;

    private string? _output;

    /// <summary>What the showing still to come opens with; a launch with <c>--freeze</c> opens its first showing frozen.</summary>
    private PendingShowing _pending = PendingShowing.None with { Frozen = context.Launch.Freeze, ActivationToken = setup.ActivationToken };

    internal PendingShowing Pending
    {
        get => _pending;
        set => _pending = value;
    }

    private DrawingRequestLifecycle? _drawing;

    internal DrawingRequestLifecycle Drawing => _drawing ??= new( this, _controller, _time, _host, _receipts, _completions );

    /// <summary>A showing owned the session, so a hide saves it: an overlay activated, or the tray chose a board. Never taken back.</summary>
    private bool _hasActivated;

    /// <summary>The startup mode no longer waits for the first activation. Never taken back.</summary>
    private bool _startupModeApplied;

    private DaemonPolicy? _daemonPolicy;

    /// <summary>The launch restored a session and is not a daemon's, until its first showing says what came back.</summary>
    private bool _announceRestore = setup.AnnounceRestore;

    private readonly Func<int, bool> _containsGlyph = setup.ContainsGlyph;

    // The activation listener holds this across its stopping check and enqueue. The owner holds it when it enters Stopped.
    internal object StopGate { get; } = new( );

    // Only Transition writes this state. The activation listener reads it to refuse requests during shutdown.
    private volatile ShowingState _state = new ShowingState.Hidden( );

    internal ShowingState State
    {
        get => _state;
        private set => _state = value;
    }

    /// <summary>The overlay shown now; null while hidden.</summary>
    internal WaylandOverlayRuntime? Overlay => State.Overlay;

    /// <summary>Whether the owner loop is stopping.</summary>
    internal bool Stopped => State is ShowingState.Stopped;

    /// <summary>An overlay that closed or was unmapped had failed, or a stop asked as a failure: the launch exits with a failure.</summary>
    internal bool Failed { get; private set; }

    /// <summary>
    /// Whether the opening of the overlay shown has run to its end, so App failures toast at once; no longer once the overlay is asked to hide,
    /// hides or stops.
    /// </summary>
    internal bool OpeningFinished => State is ShowingState.Open { Finished: true };

    /// <summary>Whether a showing owned the session: one activated, or the tray chose a board.</summary>
    internal bool HasActivated => _hasActivated || Overlay?.HasActivated == true;

    /// <summary>The focused-output lookups still running; disposal waits for them.</summary>
    internal Task OutputLookups => _outputLookupWork;

    /// <summary>The showing requests resolve against: the one a stop keeps, or the state itself.</summary>
    internal ShowingState Current => State is ShowingState.Stopped stopped ? stopped.Showing : State;

    public bool TryHandle( Effect effect )
    {
        switch ( effect )
        {
            case Exit:
                ExitShowing( );

                return true;
            case FocusOutput focus:
                Overlay?.FocusOutput( focus.Next );

                return true;
            case SetCursor cursor:
                Overlay?.SetCursor( cursor.Shape );

                return true;
            case EnableTextInput:
                Overlay?.SynchronizeTextOwner( );

                return true;
            default:
                return false;
        }
    }

    public bool TryAnswer( OwnerResult result )
    {
        if ( result is not FocusedOutputFound found )
        {
            return false;
        }

        CompleteOutputLookup( found );

        return true;
    }

    public bool TryHandle( OwnerResult result )
    {
        switch ( result )
        {
            case ShowRequested or ToggleRequested or PassthroughRequested or DrawRequested or CommandRequested or HoldDeadline:
                Control( result );

                return true;
            case QuestionWake:
                return true;
            case StopRequested stop:
                Failed |= stop.Failed;
                Transition( new ShowingEvent.StopAsked( ) );

                return true;
            default:
                return false;
        }
    }

    /// <summary>After each step, portal drawing settles; once the session has seen the overlay's activation, the pending show or hide is applied.</summary>
    public void AfterStep( )
    {
        Drawing.SettleDrawToggle( );
        AdvanceQuestion( );
        ApplyLifecycleAction( );
        AdvanceQuestion( );
        FinishRemoteWaits( );
    }

    internal void SetQuestionShowing( bool show )
    {
        if ( show )
        {
            Show( );
        }
        else if ( !Stopped && Current.WantsShowing )
        {
            Transition( new ShowingEvent.ExitAsked( CountTourHide: false ) );
        }
    }

    /// <summary>The owner loop starts: requests from here on are debounced and resolved against whether a showing is wanted.</summary>
    internal void Start( ) =>
        _daemonPolicy = new( TimeSpan.FromMilliseconds( _host.Config.Daemon.ActivationDebounceMs ), _time.TimestampFrequency );

    /// <summary>A launch with <c>--active</c> or <c>--freeze</c> shows the overlay as the owner loop starts.</summary>
    internal void ShowAtStart( )
    {
        if ( _startVisible )
        {
            TryShowOverlay( );
        }
    }

    /// <summary>The output a launch without the daemon opens on: the preferred one, or the one the compositor reported focused at start.</summary>
    internal void OpenOn( string? output ) => _output = output;

    /// <summary>Applies the waiting startup mode, transfers session ownership, and returns whether the overlay activated.</summary>
    internal bool TryApplyActivation( )
    {
        if ( Overlay?.HasActivated != true )
        {
            return false;
        }

        ApplyMode( );
        RecordActivation( sessionOwned: true );

        return true;
    }

    /// <summary>Shutdown's first step: failures wait again, and the overlay is unmapped and disposed, keeping whether it activated or failed.</summary>
    internal void UnmapForShutdown( )
    {
        _questions?.Advance( QuestionShowing.Stopped, _host.Config.Daemon.AllowRemoteControl );
        var overlay = Overlay;
        Transition( new ShowingEvent.OverlayGone( ) );
        RecordActivation( sessionOwned: overlay?.HasActivated == true );
        Failed |= overlay?.Failed == true;
        try
        {
            overlay?.UnmapForDialog( );
        }
        finally
        {
            overlay?.Dispose( );
            _controller.EndQuestionChipShowing( );
        }
    }

    internal void FinishQuestionsForShutdown( ) => _questions?.FinishShutdown( );

    /// <summary>
    /// The first activation's one writer: the session becomes the showing's to save once <paramref name="sessionOwned"/>, and the startup mode
    /// stops waiting once <paramref name="modeApplied"/>. A step that learns neither changes nothing.
    /// </summary>
    private void RecordActivation( bool sessionOwned, bool modeApplied = false )
    {
        _hasActivated |= sessionOwned;
        _startupModeApplied |= modeApplied;
    }

    /// <summary>The application ends: the overlay still held, if any, is disposed.</summary>
    internal void DisposeOverlay( ) => Overlay?.Dispose( );

    /// <summary>The one writer of the showing. A focused-output lookup the change leaves is cancelled and disposed, whatever the change was.</summary>
    private void Transition( ShowingEvent change )
    {
        var before = Current;
        if ( change is ShowingEvent.StopAsked )
        {
            lock ( StopGate )
            {
                State = State.After( change );
            }
        }
        else
        {
            State = State.After( change );
        }

        if ( before is ShowingState.FindingOutput finding && !ReferenceEquals( Current, finding ) )
        {
            finding.Stop.Cancel( );
            finding.Stop.Dispose( );
        }
    }
}
