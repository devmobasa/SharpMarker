using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Composition and event dispatch. Panels receive purpose-specific contexts; only SessionOwner publishes sessions.</summary>
public sealed partial class InteractionController
{
    private readonly InteractionRuntime _runtime;

    /// <summary>The clock a new session is dated by.</summary>
    private readonly TimeProvider _time;

    public InteractionController( AppConfig config, TimeProvider time, ITextLayoutEngine layout, Size2 size, Session? session = null,
        IEnumerable<CommandChordGroup>? chordGroups = null, UiText? uiText = null )
    {
        _time = time;
        _runtime = new( config, time, layout, size, session, chordGroups, uiText );
    }

    public UiText UiText => _runtime.UiText;

    public event Action<Exception>? EditFailed
    {
        add => _runtime.EditFailed += value;
        remove => _runtime.EditFailed -= value;
    }

    public AppState State => _runtime.State;

    public string ToolName => StatusFormat.ToolName( State, State.Session.Tools.CurrentTool, UiText );

    public void ConfigureProductVersion( string version ) => State.ProductVersion = version;

    /// <summary>The committed session with the underlying tool while erasing temporarily; hold state and sticky-note mode remain runtime-only.</summary>
    public Session PersistenceSnapshot => _runtime.PersistenceSnapshot;

    public Session? DrawingBeforeTour => _runtime.Onboarding.SessionBeforePractice;

    /// <summary>Applies the tour's file-action rule to a host action with its own dialog or menu.</summary>
    public bool RefuseTourFileAction( )
    {
        if ( !_runtime.Onboarding.RefuseFileAction( ) )
        {
            return false;
        }

        _runtime.SettleWithoutOutcome( );

        return true;
    }

    public InputRouter Router => _runtime.Router;

    internal TouchPressPolicy ClassifyTouchPress( Point2 point, Modifiers mods ) => TouchPressRouting.Classify( _runtime, point, mods );

    public CommandCatalog Commands => _runtime.Commands;

    public WidgetContext Widgets => _runtime.Widgets;

    public void ReportInterfaceFontCoverage( Func<int, bool> containsGlyph )
    {
        _runtime.Decisions.ReportInterfaceFontCoverage( containsGlyph );
        _runtime.SettleWithoutOutcome( );
    }

    public void ConfigureFonts( FontCatalog fonts )
    {
        _runtime.Styles.ConfigureFonts( fonts );
        _runtime.SettleWithoutOutcome( );
    }

    public Outcome Handle( InputEvent input ) => _runtime.Handle( input );

    /// <summary>The frame. Pages that other monitors stopped showing, as after another session opened, are let go first.</summary>
    public ImmutableArray<DisplayNode> Build( )
    {
        ForgetStalePages( );

        return _runtime.Build( );
    }

    public TimeSpan? NextDelay( ) => _runtime.NextDelay( );

    public Availability Availability( string name, object? value = null ) => _runtime.Availability( name, value, UiText );

    public Outcome Execute( string name, object? value = null, Modifiers mods = Modifiers.None, Point2? anchor = null ) =>
        _runtime.Execute( name, value, mods, anchor );

    /// <summary>Runs a named shortcut without inventing a held key, retaining typing/help eligibility and tool-toggle behavior.</summary>
    public Outcome ExecuteShortcut( string name ) => _runtime.ExecuteShortcut( name );

    public ITextLayoutEngine TextLayout => State.ShapeContext.TextLayout;

    /// <summary>Opens the board a launch starts on, by its id; see SceneCommands.ApplyStart.</summary>
    public Outcome ApplyStart( string board ) => _runtime.SettleAfterChange( _runtime.Scenes.ApplyStart( board ) );

    public bool IsViewGestureActive => _runtime.ViewMotion.Active;

    public void SettleView( ) => _runtime.SettleView( );

    public bool IsTransitioning => _runtime.IsTransitioning;

    public void SettleVisualTransitions( ) => _runtime.SettleVisualTransitions( );

    /// <summary>Follows the desktop's scheme, accent and reduced motion without a reload; false when nothing changed.</summary>
    public bool ApplyDesktopAppearance( bool light, string? accent, bool reducedMotion )
    {
        var changed = _runtime.ApplyDesktopAppearance( light, accent, reducedMotion );
        if ( changed )
        {
            _runtime.SettleWithoutOutcome( );
        }

        return changed;
    }

    public bool Antialiasing => State.Config.Performance.EnableAntialiasing;

    /// <summary>
    /// The overlay's chrome uses its light palette explicitly, or when Auto follows a light desktop preference; a theme previewed in the
    /// palette shows as it would.
    /// </summary>
    public bool LightChrome => State.Config.Ui.IsLight( State.PalettePreview?.Theme ?? State.Config.Ui.Theme );

    public Rgba? ChromeAccent
    {
        get
        {
            var ui = State.Config.Ui;
            var chosen = ui.Accent == UiAccentNames.Desktop ? ui.DesktopAccent : ui.Accent;

            return Rgba.TryParseHex( chosen, out var color ) ? color : null;
        }
    }

    /// <summary>The colours the drawing is shown in, by the current colour profile, with the text halos <c>drawing.textHaloColor</c> asks for.</summary>
    public InkColors Colors => State
        .ProfileViews.For( State.PalettePreview?.Profile ?? State.RenderProfileId, State.StrokeHalo, State.Config.RenderProfiles.ApplyToCanvas )
        .WithTextHalo( State.Config.Drawing.TextHaloColor );

    /// <summary>
    /// Exports choose independently of canvas visibility and never recolour chrome. Their text halos read what the screen shows under a live
    /// page, so they come out as on screen.
    /// </summary>
    public InkColors ExportColors => State
        .ProfileViews.For( ExportProfileId( ), State.StrokeHalo, true, export: true )
        .WithTextHalo( State.Config.Drawing.TextHaloColor )
        .OverScreen( State.Viewport );

    private string ExportProfileId( ) => State.Config.RenderProfiles.Export switch
    {
        RenderProfileExport.Active => State.RenderProfileId,
        RenderProfileExport.Profile => State.Config.RenderProfiles.ExportProfile ?? RenderProfileNames.Normal,
        _ => RenderProfileNames.Normal
    };

    /// <summary>
    /// Whether the background shown covers the desktop, as the board editor shows it while it is open; a replay may show a transparent frame of
    /// a scene now on a board.
    /// </summary>
    public bool IsOpaque => State.ShownBackdrop.Board is { A: 255 };

    /// <summary>
    /// What shutting down ends and saves. What an end of passthrough told goes out with it if it still waits for an entry point: none follows.
    /// </summary>
    public Outcome PrepareShutdown( )
    {
        var prepared = _runtime
            .Redactions.Fail( deliberate: true )
            .Combine( _runtime.EndInProgress( InProgress.StylePreview | InProgress.ImageCrop | InProgress.Text | InProgress.Capture, "Shutdown" ) )
            .Combine( _runtime.StyleView.FlushHighlightSave( ) )
            .Combine( _runtime.Onboarding.Settle( ) );

        return _runtime.Passthrough.WithLeft( _runtime.PaletteHistory.SaveChangedRecents( prepared ) );
    }

    public Outcome Suspend( bool countTourHide = true ) => _runtime.Suspend( countTourHide );

    /// <summary>The recorder of the recording that began with <paramref name="start"/> stopped by itself, so what it wrote is saved.</summary>
    public Outcome RecordingEnded( OperationId start ) => _runtime.SettleAfterChange( _runtime.Recording.RecorderEnded( start ) );

    /// <summary>A recorder given up on has ended, so another can start.</summary>
    public void RecordingAbandoned( )
    {
        _runtime.Recording.RecordingAbandoned( );
        _runtime.SettleWithoutOutcome( );
    }

    /// <summary>A host without recording metadata still offers the unfinished take.</summary>
    public void RecordingFound( ) => RecordingFound( new( LocalNames.UnfinishedRecording, 1, null, TimeSpan.Zero, 0 ) );

    /// <summary>A worker's inspected recording condition, or no remaining take.</summary>
    public void RecordingFound( RecordingFacts? facts )
    {
        _runtime.Decisions.RecordingFound( facts );
        _runtime.SettleWithoutOutcome( );
    }

    public string? RecordingCondition => State.UnfinishedRecording ? _runtime.Decisions.RecordingCondition : null;

    public Outcome DecodeBackground( AssetId asset ) => _runtime.DecodeBackground( asset );

    public Outcome DecodeObject( AssetId asset ) => _runtime.DecodeObject( asset );

    /// <summary>
    /// Opens <paramref name="target"/> for the tray item <paramref name="link"/> as an operation that holds the overlay's foreground, as
    /// Settings does; a refusal is told as a notice.
    /// </summary>
    public Outcome OpenTrayLink( string link, string target ) => _runtime.SettleAfterChange( _runtime.Chrome.OpenTrayLink( link, target ) );

    public void ConfigureLogFolder( string? folder ) => _runtime.HostCapabilities.LogFolder = folder;

    public bool HasGesture => State.HasPreview || State.PreviewTools is not null || Router.Captured is not null;

    public bool? CaptureExitOverride
    {
        get => _runtime.CaptureExitOverride;
        set => _runtime.CaptureExitOverride = value;
    }

    /// <summary>Tells a notice from outside an input or a command; the chrome settles around it at once.</summary>
    public void Tell( string notice )
    {
        State.Notices.Tell( notice );
        _runtime.SettleWithoutOutcome( );
    }

    public void ShowRecordingPortalPurpose( string notice )
    {
        if ( State.Recording == RecordingPhase.Starting )
        {
            State.Notices.ShowRecordingPortalPurpose( notice );
            _runtime.SettleWithoutOutcome( );
        }
    }

    public void ClearRecordingPortalPurpose( )
    {
        if ( State.Notices.ClearRecordingPortalPurpose( ) )
        {
            _runtime.SettleWithoutOutcome( );
        }
    }

    /// <summary>Whether the independent Result slot currently contains a toast.</summary>
    public bool NoticeToastShown => _runtime.NoticeToastShown;

    public void OfferSettings( string message, ConfiguratorFieldTarget field ) => _runtime.Results.Settings( message, field );

    public void ReportWorkerNotice( WorkerNotice notice )
    {
        _runtime.Results.TryWorker( notice, notice.Format( UiText ) );
        _runtime.SettleWithoutOutcome( );
    }

    /// <summary>
    /// After a launch restored a session, says how many drawings came back on the live desktop's page shown and offers to clear them;
    /// returns whether it did. The App asks once, as a launch's overlay first shows.
    /// </summary>
    public bool AnnounceRestoredDrawings( )
    {
        var announced = _runtime.AnnounceRestoredDrawings( );
        _runtime.SettleWithoutOutcome( );

        return announced;
    }

    /// <summary>Whether the shown overlay can capture its output directly, so capture commands pick their region over a frozen frame.</summary>
    public bool DirectCapture
    {
        get => _runtime.RegionPicking.DirectCapture;
        set => _runtime.RegionPicking.DirectCapture = value;
    }

    public Func<string, WorkerNoticeId?>? CaptureCommandRefusal
    {
        get => _runtime.HostCapabilities.CaptureCommandRefusal;
        set => _runtime.HostCapabilities.CaptureCommandRefusal = value;
    }

    /// <summary>Whether the shown overlay can stay mapped without the keyboard and with only part of it taking input, so passthrough works.</summary>
    public bool PassthroughSupported
    {
        get => _runtime.Passthrough.Supported;
        set => _runtime.Passthrough.Supported = value;
    }

    /// <summary>Passthrough lets input reach the desktop: the overlay gives up the keyboard and takes pointer input on its chip alone.</summary>
    public bool Passthrough => State.ChromeMode == ChromeMode.Passthrough;

    /// <summary>Passthrough with input reaching the desktop now: no drawing, contact or drawing surface holds it.</summary>
    public bool PassingThrough => _runtime.Passthrough.PassingThrough;

    /// <summary>Passthrough with the keyboard wanted exclusively: drawing owns input, or a held request waits for the keyboard.</summary>
    public bool DrawingKeyboard => _runtime.Passthrough.OwnsInput || _runtime.Passthrough.AcquiringInput;

    /// <summary>Whether the laser or the spotlight is on.</summary>
    public PresentationMode PresentationMode => _runtime.Canvas.Presentation.Mode;

    /// <summary>A held drawing request still waiting for the keyboard focus.</summary>
    public bool AcquiringInput => _runtime.Passthrough.AcquiringInput;

    /// <summary>The part of the overlay that takes pointer input, in surface coordinates: all of it, or while input passes through only the chip.</summary>
    public Rect2? InputArea => PassingThrough ? _runtime.Passthrough.Layout.InputArea : null;

    /// <summary>
    /// A held drawing key was pressed: passthrough starts if needed and draws until <see cref="ReleaseDrawing"/> with the returned
    /// generation. A null generation means passthrough was refused.
    /// </summary>
    public (Outcome Result, long? Generation) HoldDrawing( )
    {
        var held = _runtime.Passthrough.HoldDrawing( );

        return (_runtime.SettleAfterChange( held.Result ), held.Generation);
    }

    /// <summary>A held drawing key was released, or its source was lost: only the held request of that generation ends.</summary>
    public Outcome ReleaseDrawing( long generation ) => _runtime.SettleAfterChange( _runtime.Passthrough.ReleaseDrawing( generation ) );

    /// <summary>Where the pointer last was, on screen.</summary>
    public Point2 Pointer => _runtime.Held.Pointer;

    /// <summary>The compositor's windows on this output, in scene coordinates, topmost first, for the region picker that asked for them.</summary>
    public ScreenQuestion? BeginScreenQuestion( string question, QuestionTarget target, ExternalCommandOrigin origin ) =>
        ScreenQuestion.Open( _runtime, question, target, origin );

    public Outcome EndScreenQuestion( ScreenQuestion question ) => question.Close( );

    public Outcome ShowPickerWindows( int picker, IReadOnlyList<PickerWindow> windows ) =>
        _runtime.SettleAfterChange( _runtime.RegionPicking.ShowWindows( picker, windows ) );

    public void ShowRecoveryNotice( int count, string? condition = null )
    {
        _runtime.Decisions.RecoveriesFound( count, condition );
        _runtime.SettleWithoutOutcome( );
    }

    /// <summary>
    /// The saved tour and tip state, read off the owner thread; until it arrives neither shows. What a tour replayed meanwhile did comes back
    /// to be saved.
    /// </summary>
    public Outcome ConfigureOnboarding( OnboardingDocument document, bool offerBackground = false, bool showing = true, Func<string?>? showHideKey = null )
    {
        if ( showHideKey is not null )
        {
            _runtime.Onboarding.ConfigureDesktop( showHideKey, 0 );
        }

        _runtime.Onboarding.Configure( document, offerBackground, showing );

        return _runtime.SettleAfterChange( Outcome.Ignored );
    }

    public void ConfigureTourImport( TourImportPreview preview ) => _runtime.Onboarding.ConfigureImport( preview );

    /// <summary>Show an explicitly chosen startup board before offering the automatic tour on the next showing.</summary>
    public void DeferAutomaticTour( ) => _runtime.Onboarding.SetAutomaticTourDeferred( true );

    public void ConfigureTourPermission( Action? open ) => _runtime.Onboarding.ConfigurePermission( open );

    public void ConfigureTourDesktop( Func<string?> showHideKey, int integrationParts = 0 ) =>
        _runtime.Onboarding.ConfigureDesktop( showHideKey, integrationParts );

    public Outcome BeginOnboardingShowing( )
    {
        _runtime.Decisions.Opening( );
        _runtime.Onboarding.BeginShowing( );

        return _runtime.SettleAfterChange( Outcome.Ignored );
    }

    public Outcome BackgroundModeFinished( string? path, string? failure, ConfiguratorFieldTarget? field = null ) =>
        _runtime.SettleAfterChange( _runtime.Onboarding.BackgroundFinished( path, failure, field ) );

    public Session CreateSession( string name ) => SessionDefaults.NewSession( name, _time, State.Config );

    public void ConfigureSessions( SessionPanelInfo info )
    {
        _runtime.ConfigureSessions( info );
        _runtime.SettleWithoutOutcome( );
    }

    public void ConfigureStyleLibrary( bool available ) => _runtime.StyleLibraryAvailable = available;

    /// <summary>
    /// Installs the style library, at startup or when it changes mid-session. A chosen named preset that is gone is cleared with the
    /// tools it would restore, a chosen palette past the end is clamped, and the slot highlights follow the slots from the next frame.
    /// </summary>
    public void ConfigureStyles( ImmutableArray<ToolPreset> presets, ImmutableArray<ColorPalette> palettes, ImmutableArray<PresetSlot?> slots = default )
    {
        State.StyleLibrary.Install( presets, palettes, slots );
        _runtime.SettleWithoutOutcome( );
    }

    public Outcome ApplyConfiguration( AppConfig config, UiText? uiText = null ) => _runtime.ApplyConfiguration( config, uiText );

    public Outcome ApplyInterfaceLanguage( UiText text ) => _runtime.ApplyInterfaceLanguage( text );

    public Outcome ConfigureToolbar( ToolbarConfig config ) => SettledOutside( _runtime.ToolbarCommands.ConfigureToolbar( config ) );

    public void RestoreToolbar( ToolbarConfig config )
    {
        _runtime.ToolbarCommands.RestoreToolbar( config );
        _runtime.SettleWithoutOutcome( );
    }

    public void ApplyShowAtStart( )
    {
        _runtime.ToolbarCommands.ApplyShowAtStart( );
        _runtime.SettleWithoutOutcome( );
    }

    public void ConfigureOverlayPreferences( OverlayPreferences preferences )
    {
        _runtime.ConfigureOverlayPreferences( preferences );
        _runtime.SettleWithoutOutcome( );
    }

    public void RestorePaletteRecents( PaletteRecents recents ) => _runtime.PaletteHistory.RestorePaletteRecents( recents );

    public Outcome OpenToolbarMenu( string pane, Rect2 anchor ) => SettledOutside( _runtime.ToolbarCommands.OpenToolbarMenu( pane, anchor ) );

    public StyleEditSession? BeginStyleEdit( StyleTarget? target = null )
    {
        var edit = _runtime.Styles.BeginStyleEdit( target );
        _runtime.SettleWithoutOutcome( );

        return edit;
    }

    public Outcome OpenColorPicker( ) => SettledOutside( _runtime.ToolbarCommands.OpenColorPicker( ) );

    public Outcome BeginEyedropper( ) => SettledOutside( _runtime.ToolbarCommands.BeginEyedropper( ) );

    /// <summary>
    /// Settles a change made outside input or commands and returns its effects, including any pending ring save they trigger and what ending
    /// passthrough told, as a modal surface the change opens ends it. The tour's and the tips' effects wait for the next input or command.
    /// </summary>
    private Outcome SettledOutside( Outcome outcome )
    {
        _runtime.SettleWithoutOutcome( );
        var settled = _runtime.StyleView.SavePendingHighlight( outcome );

        return _runtime.Passthrough.WithLeft( settled );
    }

    /// <summary>
    /// The overlay's size changed, or, across several monitors, the toolbar and keyboard moved to another monitor: <paramref name="surfaceOffset"/>
    /// is then that monitor's place on the shared canvas. Without one, the surface keeps its place. A freeze of every monitor follows the
    /// toolbar to the monitor at <paramref name="arrived"/>; any other change of the viewport ends a freeze.
    /// </summary>
    public Outcome ResizeViewport( Size2 size, Vector2? surfaceOffset = null, MonitorPlace? arrived = null )
    {
        var outcome = _runtime.Scenes.ResizeViewport( size, surfaceOffset, arrived );

        // A measurement and the windows it snaps to belong to the old viewport, so the ruler closes.
        if ( _runtime.RegionPicking.Measuring )
        {
            outcome = outcome.Combine( _runtime.RegionPicking.EndMeasure( ) );
            State.Notices.Tell( _runtime.UiText.RuntimeNotices.MeasureOutputChanged );
        }

        // The resize ended the freeze the region picker picks over and the one on its way, and its windows belong to the old viewport, so
        // it closes, as it does when the toolbar moves to another monitor, rather than waiting for pixels that no longer come.
        if ( _runtime.RegionPicking.Picking )
        {
            outcome = outcome.Combine( _runtime.RegionPicking.End( "" ) );
        }

        // An output that became too small for the board peek's strip shows the boards and pages panel in its place, as opening it there would.
        if ( State.Surfaces.Contains( BoardPeekSurface.SurfaceId ) && !BoardPeekLayout.Fits( size ) )
        {
            outcome = outcome.Combine( _runtime.Scenes.OpenBoardsPanel( null ) );
        }

        return _runtime.SettleAfterChange( outcome );
    }
}

file static class LocalNames
{
    internal const string UnfinishedRecording = "unfinished";
}
