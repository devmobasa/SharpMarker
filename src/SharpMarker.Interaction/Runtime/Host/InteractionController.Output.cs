using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    /// <summary>Output metadata from the display owner, never part of the saved session.</summary>
    /// <param name="views">How many monitors the overlay covers at once; above one, what needs a single monitor, such as blur, is unavailable.</param>
    /// <param name="connectedCount">All connected monitors, including those left out of a shared canvas; otherwise count.</param>
    /// <remarks>The platform reports the outputs on every step; only a change settles the chrome, whose status line may name them.</remarks>
    public void ConfigureOutputs( string? activeName, int count, bool moveSupported = true, int views = 1, int? connectedCount = null )
    {
        var outputs = new OutputMetadata( activeName, count, connectedCount ?? count, moveSupported, views );
        if ( State.Outputs == outputs )
        {
            return;
        }

        State.Outputs = outputs;
        _runtime.SettleWithoutOutcome( );
    }

    /// <summary>
    /// Nothing is under way that moving the toolbar and keyboard to another monitor would interrupt: no press or gesture, text edit, menu,
    /// panel or dialog.
    /// </summary>
    public bool CanFollowPointer => _runtime.CanFollowPointer( );

    /// <summary>
    /// A press on another monitor may act at once: nothing is under way that the toolbar would have to leave, the toolbar's monitor is at
    /// 100%, frozen or not, and the press draws with an ink or shape tool, which works wherever it lands. Anything else, such as text,
    /// selection or a menu, waits for the toolbar to move there. So does a press while the toolbar's monitor passes input through, unless
    /// <paramref name="toolbarStays"/>: then the press draws on its own while the toolbar's monitor keeps passing input through.
    /// </summary>
    public bool PressActsAcrossMonitors( MouseButton button, bool toolbarStays ) => _runtime.CanPressElsewhere( ) &&
                                                                                    button == MouseButton.Left &&
                                                                                    DrawsAnywhere( State.Session.Tools.CurrentTool ) &&
                                                                                    (!Passthrough || toolbarStays && IsDrawableBesidePassthrough( ));

    /// <summary>
    /// Beside a monitor in passthrough, any ink or shape tool draws; a freeform polygon, which keys finish and cancel, only once drawing has
    /// taken the keyboard back, as input passing through leaves the keys with the desktop.
    /// </summary>
    private bool IsDrawableBesidePassthrough( ) =>
        !PassingThrough || State.Session.Tools is not { CurrentTool: Tool.Polygon, Polygon.Kind: PolygonGeneratorKind.Freeform };

    /// <summary>The pointer presents, with the laser, the spotlight or click highlights, so the toolbar's monitor follows it at once.</summary>
    public bool PresentsWithPointer => PresentationMode != PresentationMode.None || State.Session.Tools.CurrentTool is Tool.Laser or Tool.Spotlight or
        Tool.ClickHighlights;

    private static bool DrawsAnywhere( Tool tool ) => tool is Tool.Pen or Tool.Highlighter or Tool.Line or Tool.Arrow or Tool.Rectangle or Tool.Ellipse or
        Tool.Eraser or Tool.Polygon or Tool.ShapePen or Tool.Redaction;

    /// <summary>
    /// Anchors a canvas shown across several monitors for the first time at the place of the monitor it opened on, so what was drawn there
    /// stays where it was; a canvas that has an anchor keeps it.
    /// </summary>
    [SettlesNothing( "It publishes only where the canvas sits in the desktop layout, which no surface draws." )]
    public void AnchorCanvas( Point2 origin ) => _runtime.AnchorCanvas( origin );

    /// <summary>Where the session's canvas sits in the desktop layout, or none while it has only been shown on one monitor.</summary>
    public Point2? CanvasAnchor => State.Session.CanvasAnchor;

    /// <summary>The toolbar moves to another monitor of the same showing: what holds it closes, and notices and tips move with it.</summary>
    public Outcome PrepareToolbarMove( ) => _runtime.SettleAfterChange( _runtime.PrepareOutputMove( keepNotices: true ) );

    /// <summary>
    /// An operation under way belongs to the toolbar's monitor, as a paste placed where it was asked, a freeze, a colour sample or text
    /// recognition do, or a screen question is open there, so the toolbar stays until it ends, however it would move: by the pointer, a click
    /// or Next monitor.
    /// </summary>
    public bool HoldsItsMonitor => _runtime.IsOutputMoveBusy( );

    /// <summary>A zoom or freeze shows the toolbar monitor's own desktop, so the toolbar stays on that monitor until it ends.</summary>
    public bool IsZoomedOrFrozen => State.Viewport is not { Zoom: 1, Frozen: null } || State.Freeze.HeldByUser;

    /// <summary>
    /// The toolbar arrived on a monitor that keeps its own passthrough: input passes to its desktop again, or it takes drawing again. Where
    /// its page has a board or its desktop is frozen, it takes drawing.
    /// </summary>
    public Outcome TakeMonitorPassthrough( bool passes ) => _runtime.SettleAfterChange( _runtime.Passthrough.TakeMonitorPassthrough( passes ) );

    /// <summary>Settles input only after a move is admitted and its target still exists.</summary>
    public Outcome PrepareOutputMove( ) => _runtime.SettleAfterChange( _runtime.PrepareOutputMove( ) );

    /// <summary>
    /// Adopts the roles the display owner supplied so later overlay saves keep them, then prepares their save with any pending ring size.
    /// </summary>
    [SettlesNothing( "It keeps the roles that the display owner already follows and returns their save; no surface is laid out by them." )]
    public Outcome SaveMonitorRoles( AppConfig config, MonitorsConfig monitors )
    {
        State.Config = State.Config with { Overlay = State.Config.Overlay with { Monitors = monitors } };
        var changed = config with { Overlay = config.Overlay with { Monitors = monitors } };

        return _runtime.StyleView.SavePendingHighlight( Outcome.With( new SaveConfiguration( changed ) ) );
    }

    /// <summary>Whether Next or Previous monitor may run now, as the command answers, so the display owner never names the command.</summary>
    public Availability OutputMoveAvailability( bool next ) => Availability( OutputMoveCommand( next ) );

    /// <summary>Runs Next or Previous monitor as a command, which tells why a move that is unavailable cannot happen.</summary>
    public Outcome ExecuteOutputMove( bool next ) => Execute( OutputMoveCommand( next ) );

    private static string OutputMoveCommand( bool next ) => next ? CommandNames.FocusNextOutput : CommandNames.FocusPrevOutput;
}
