using SharpMarker.Config;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Recording;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The chrome: what the chrome modes hide (Focus mode and passthrough all of it, Presenter mode what its <c>overlay.presenter…</c> settings
/// say), the recording, which parts are wanted, the colour profile and the monitors. Each change counts in the chrome revision.
/// </summary>
public sealed partial class AppState
{
    private ChromeMode _chromeMode;

    /// <summary>
    /// Presenter, Focus or passthrough mode hides chrome without changing what is configured to show; nothing of it is saved. A recording
    /// hides it while its stage says so: <see cref="ChromeMode.Recording"/> is never set, only derived.
    /// </summary>
    public ChromeMode ChromeMode
    {
        get => RecordingStage.HidesChrome ? ChromeMode.Recording : _chromeMode;
        internal set => Change( ref _chromeMode, value, ref _chromeRevision );
    }

    /// <summary>Where a screen recording has got to; it runs beside the document and never changes it. The start card open is the offer.</summary>
    public RecordingPhase Recording => IsRecordingOffered ? RecordingPhase.Ready : RecordingStage.Phase;

    private bool IsRecordingOffered => RecordingStage.Phase == RecordingPhase.Idle && Surfaces.Contains( new( RecordingStartSurface.Name ) );

    private RecordingStage _recordingStage = RecordingStage.Idle;

    /// <summary>The screen recording's stage. <see cref="ChangeRecording"/> is its only writer.</summary>
    internal RecordingStage RecordingStage => _recordingStage;

    /// <summary>The only transition of the recording's stage, which <see cref="RecordingLifecycle"/> drives.</summary>
    internal void ChangeRecording( RecordingEvent change ) => Change( ref _recordingStage, RecordingStage.After( change ), ref _chromeRevision );

    /// <summary>A crash left a recording that can be recovered or discarded.</summary>
    public bool UnfinishedRecording { get; internal set; }

    /// <summary>A chrome mode is on, whatever it hides; the tour's card and the shortcut tips wait until it ends.</summary>
    internal bool ChromeHidden => ChromeMode != ChromeMode.None;

    /// <summary>The mode hides the status line, and with it the zoom pill and the floating badge; notices still show, alone.</summary>
    internal bool ChromeHidesStatus => ChromeMode switch
    {
        ChromeMode.None => false,
        ChromeMode.Presenter => Config.Overlay.PresenterHideStatusBar,
        _ => true
    };

    /// <summary>The mode hides the pointer's tool preview; Presenter mode follows its live option.</summary>
    internal bool ChromeHidesToolPreview => ChromeMode switch
    {
        ChromeMode.None => false,
        ChromeMode.Presenter => Config.Overlay.PresenterHideToolPreview,
        _ => true
    };

    /// <summary>The mode hides the toolbar entirely; Presenter mode can keep it, or leave its Restore chip instead.</summary>
    internal bool ChromeHidesToolbar => ChromeMode switch
    {
        ChromeMode.None => false,
        ChromeMode.Presenter => Config.Overlay is { PresenterHideToolbar: true, PresenterToolbarMode: PresenterToolbar.Hidden },
        _ => true
    };

    /// <summary>Presenter mode shows a toolbar that shows as its Restore chip; a hidden toolbar stays hidden.</summary>
    internal bool ChromeShrinksToolbar =>
        ChromeMode == ChromeMode.Presenter && Config.Overlay is { PresenterHideToolbar: true, PresenterToolbarMode: PresenterToolbar.Micro };

    /// <summary>The mode hides or shrinks the toolbar, so a toolbar key leaves it.</summary>
    internal bool ChromeTakesToolbar => ChromeHidesToolbar || ChromeShrinksToolbar;

    /// <summary>Presenter mode with the locked Laser: the canvas does not draw, and no other tool can be chosen.</summary>
    internal bool PresenterToolLocked =>
        ChromeMode == ChromeMode.Presenter && Config.Overlay.PresenterToolBehavior == PresenterToolBehavior.LaserLocked;

    /// <summary>The status line is on and no mode hides it.</summary>
    internal bool StatusBarShown => StatusVisible && !ChromeHidesStatus;

    private bool _statusVisible;

    public bool StatusVisible
    {
        get => _statusVisible;
        internal set => Change( ref _statusVisible, value, ref _chromeRevision );
    }

    private bool _floatingBadgeVisible;

    public bool FloatingBadgeVisible
    {
        get => _floatingBadgeVisible;
        internal set => Change( ref _floatingBadgeVisible, value, ref _chromeRevision );
    }

    private bool _zoomPillVisible;

    /// <summary>The zoom pill is wanted; the configuration decides how the overlay starts, and the Zoom pill command changes it for this run.</summary>
    public bool ZoomPillVisible
    {
        get => _zoomPillVisible;
        internal set => Change( ref _zoomPillVisible, value, ref _chromeRevision );
    }

    /// <summary>The built-in identity, or Normal for a custom profile; RenderProfileId names the actual choice.</summary>
    public ColorProfile ColorProfile
    {
        get => RenderProfileNames.BuiltIn( RenderProfileId );
        internal set => RenderProfileId = RenderProfileNames.Id( value );
    }

    private string _renderProfileId = RenderProfileNames.Normal;

    public string RenderProfileId
    {
        get => _renderProfileId;
        internal set => Change( ref _renderProfileId, value, ref _chromeRevision );
    }

    private RenderProfileViews _profileViews = new( new( ) );

    internal RenderProfileViews ProfileViews
    {
        get => _profileViews;
        private set => Replace( ref _profileViews, value, ref _chromeRevision );
    }

    public string RenderProfileLabel => ProfileViews.Label( RenderProfileId );

    internal void ReloadProfiles( AppConfig config )
    {
        var before = Config.RenderProfiles.StartingId( Config.Overlay.ColorProfile );
        var after = config.RenderProfiles.StartingId( config.Overlay.ColorProfile );
        if ( before != after || !config.RenderProfiles.Contains( RenderProfileId ) )
        {
            RenderProfileId = after;
        }

        if ( config.RenderProfiles != Config.RenderProfiles )
        {
            ProfileViews = new( config.RenderProfiles );
        }
    }

    private OutputMetadata _outputs = new( null, 0, 0, true, 1 );

    /// <summary>One display-owner snapshot: movement counts participants, while switches count every connected monitor.</summary>
    internal OutputMetadata Outputs
    {
        get => _outputs;
        set => Change( ref _outputs, value, ref _chromeRevision );
    }

    public string? ActiveOutputName => Outputs.ActiveName;

    public int OutputCount => Outputs.Count;

    public int ConnectedOutputCount => Outputs.ConnectedCount;
}

internal readonly record struct OutputMetadata( string? ActiveName, int Count, int ConnectedCount, bool MoveSupported, int Views );
