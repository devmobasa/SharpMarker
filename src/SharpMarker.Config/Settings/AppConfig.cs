using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public enum OverlayMode
{
    Transparent, Whiteboard, Blackboard
}

/// <summary>How the drawing's colours are shown: as drawn, as on white paper, or with more contrast for a projector.</summary>
public enum ColorProfile
{
    Normal, Print, HighContrast
}

public enum ToolbarLayout
{
    Simple, Regular, Advanced
}

public enum ToolbarDisplay
{
    Full, Micro, Hidden
}

public enum LogLevel
{
    Trace, Debug, Information, Warning, Error, Critical, None
}

/// <summary>
/// A contrasting halo under pen strokes and shapes, so ink reads on any background: none, always, or only where the ink is hard to see over
/// the pixels beneath, which over the live desktop, whose pixels are unknown, is always. Written in the configuration as off, on and auto.
/// </summary>
public enum StrokeHalo
{
    [JsonStringEnumMemberName( "off" )] Off,

    [JsonStringEnumMemberName( "on" )] On,

    [JsonStringEnumMemberName( "auto" )] Auto
}

/// <summary>Where the input HUD's chips sit: centred or at a side, above the status line or below the toolbar.</summary>
public enum InputHudPosition
{
    BottomCenter, BottomLeft, BottomRight, TopCenter, TopLeft, TopRight
}

/// <summary>How passthrough's chip shows: in full, as a compact pill, or not at all.</summary>
public enum PassthroughChip
{
    Full, Compact, Hidden
}

/// <summary>Where passthrough's chip sits on the output.</summary>
public enum PassthroughChipPosition
{
    Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight
}

/// <summary>What passthrough draws with; an active Laser stays the Laser whatever is chosen.</summary>
public enum PassthroughDrawTool
{
    Pen, Highlighter, Laser
}

public enum BadgePosition
{
    TopLeft, TopRight, BottomLeft, BottomRight
}

public sealed record AppConfig
{
    public int SchemaVersion { get; init; } = SettingNames.CurrentSchemaVersion;

    public UiConfig Ui { get; init; } = new( );

    public PresentationConfig Overlay { get; init; } = new( );

    public RenderProfilesConfig RenderProfiles { get; init; } = new( );

    public ToolbarConfig Toolbar { get; init; } = new( );

    public InputHudConfig InputHud { get; init; } = new( );

    public ClickHighlightConfig ClickHighlight { get; init; } = new( );

    public DrawingConfig Drawing { get; init; } = new( );

    public TabletConfig Tablet { get; init; } = new( );

    public TouchConfig Touch { get; init; } = new( );

    public CaptureConfig Capture { get; init; } = new( );

    public PdfConfig Pdf { get; init; } = new( );

    public DaemonConfig Daemon { get; init; } = new( );

    public PassthroughConfig Passthrough { get; init; } = new( );

    public PerformanceConfig Performance { get; init; } = new( );

    public SessionConfig Session { get; init; } = new( );

    public BoardsConfig Boards { get; init; } = new( );

    public ImmutableDictionary<CommandId, ImmutableArray<string>> Keybindings { get; init; } = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public ImmutableArray<CommandId> KeybindingOrder { get; init; } = [];

    public LoggingConfig Logging { get; init; } = new( );

    public AppConfig Normalize( )
    {
        if ( SchemaVersion != SettingNames.CurrentSchemaVersion )
        {
            throw new ArgumentException( "Unsupported configuration schema." );
        }

        // A section normalizing leaves as it was stays the same instance, so whatever a caller derived from it, such as Settings' JSON of
        // the section, still holds after an edit elsewhere.
        return this with
        {
            Ui = ConfigValues.Same( Ui, Ui.Normalize( ) ),
            Overlay = ConfigValues.Same( Overlay, Overlay.Normalize( ) ),
            RenderProfiles = ConfigValues.Same( RenderProfiles, RenderProfiles.Normalize( ) ),
            Toolbar = ConfigValues.Same( Toolbar, Toolbar.Normalize( ) ),
            InputHud = ConfigValues.Same( InputHud, InputHud.Normalize( ) ),
            ClickHighlight = ConfigValues.Same( ClickHighlight, ClickHighlight.Normalize( ) ),
            Passthrough = ConfigValues.Same( Passthrough, Passthrough.Normalize( ) ),
            Drawing = ConfigValues.Same( Drawing, Drawing.Normalize( ) ),
            Tablet = ConfigValues.Same( Tablet, Tablet.Normalize( ) ),
            Touch = ConfigValues.Same( Touch, Touch.Normalize( ) ),
            Capture = ConfigValues.Same( Capture, Capture.Normalize( ) ),
            Pdf = ConfigValues.Same( Pdf, Pdf.Normalize( ) ),
            Daemon = ConfigValues.Same( Daemon, Daemon.Normalize( ) ),
            Performance = ConfigValues.Same( Performance, Performance.Normalize( ) ),
            Session = ConfigValues.Same( Session, Session.Normalize( ) ),
            Boards = ConfigValues.Same( Boards, Boards.Normalize( ) ),
            Keybindings = NormalizedBindings( ),
            Logging = ConfigValues.Same( Logging, Logging.Normalize( ) )
        };
    }

    /// <summary>The bindings with blank chords dropped and the rest trimmed; bindings that are clean already stay the same instance.</summary>
    private ImmutableDictionary<CommandId, ImmutableArray<string>> NormalizedBindings( )
    {
        var bindings = ImmutableDictionary.CreateBuilder<CommandId, ImmutableArray<string>>( );
        var changed = false;
        foreach ( var (id, chords) in Keybindings )
        {
            if ( id.Value is null )
            {
                changed = true;

                continue;
            }

            var trimmed = ConfigValues.Kept( chords, Trimmed( chords ) );

            changed |= trimmed != chords;
            bindings[id] = trimmed;
        }

        return changed ? bindings.ToImmutable( ) : Keybindings;
    }

    private static ImmutableArray<string> Trimmed( ImmutableArray<string> chords ) =>
    [
        .. (chords.IsDefault ? [] : chords)
            .Where( value => !string.IsNullOrWhiteSpace( value ) )
            .Select( value => value.Trim( ) )
    ];
}

/// <summary>Authored presentation defaults retain the overlay section's existing key meanings.</summary>
public sealed partial record PresentationConfig
{
    /// <summary>Reveal toolbar keys and board slots while a modifier is held without another action.</summary>
    public bool HoldHints { get; init; } = true;

    public bool ShowFrozenBadge { get; init; } = true;

    public OverlayMode DefaultMode { get; init; } = OverlayMode.Transparent;

    public bool ShowStatusBar { get; init; } = true;

    public bool ShowFloatingBadge { get; init; } = true;

    public bool FloatingBadgeAlways { get; init; }

    public BadgePosition FloatingBadgePosition { get; init; } = BadgePosition.TopLeft;

    /// <summary>
    /// The zoom pill shows in its configured corner; the Zoom pill command remembers its visibility, and the zoom then shows in the
    /// status line or the corner badge, as Wayscriber's zoom chip hands its readout on.
    /// </summary>
    public bool ShowZoomPill { get; init; } = true;

    /// <summary>The command palette lands on four small thrusters when it opens, instead of appearing in place.</summary>
    public bool AnimatePalette { get; init; } = true;

    /// <summary>How it lands, while <see cref="AnimatePalette"/> is on.</summary>
    public PaletteLandingStyle PaletteLanding { get; init; } = PaletteLandingStyle.Rocket;

    /// <summary>How large the palette is drawn, from <see cref="PaletteScaleLimits" />; its keys and the wheel change it while it is open.</summary>
    public float PaletteScale { get; init; } = PaletteScaleLimits.Default;

    /// <summary>The most rows the palette shows before it scrolls, from <see cref="PaletteRowLimits" />; a large palette may fit fewer.</summary>
    public int PaletteRows { get; init; } = PaletteRowLimits.Default;

    /// <summary>
    /// How long the status line names a command run from the palette, as Wayscriber's palette toast does; 0, the default, names none, and
    /// other values keep to <see cref="PaletteNoticeLimits" />.
    /// </summary>
    public int PaletteNoticeMs { get; init; }

    /// <summary>A right-click on the canvas and the context key open the canvas menu, as Wayscriber's context_menu.enabled; on by default.</summary>
    public bool ContextMenu { get; init; } = true;

    /// <summary>The colour profile the overlay starts in; Print and High contrast change only how the drawing is shown and exported.</summary>
    public ColorProfile ColorProfile { get; init; } = ColorProfile.Normal;

    /// <summary>
    /// The automatic tour, discovery tips, hidden-toolbar reminder and shortcut coaching share this switch; a requested replay still runs.
    /// </summary>
    public bool OnboardingHints { get; init; } = true;

    /// <summary>
    /// The toolbar, the status line, the zoom pill, the input HUD and the other floating controls slide aside while a stroke or another
    /// contact on the canvas comes near them, and back once it has gone; on by default.
    /// </summary>
    public bool ControlsDodge { get; init; } = true;

    /// <summary>
    /// Copy, Cut, Copy text from screen and a capture copied to the clipboard flash an accent outline around what they took, fading in about
    /// 350 ms; on by default.
    /// </summary>
    public bool CopyFlash { get; init; } = true;

    public string? PreferredOutput { get; init; }

    public bool MultiMonitor { get; init; } = true;

    /// <summary>
    /// Use several monitors: the overlay covers every monitor taking part at once, with one canvas across them, and the toolbar and keyboard
    /// follow the pointer. Off, the default, it shows on one monitor at a time.
    /// </summary>
    public bool UseSeveralMonitors { get; init; }

    /// <summary>
    /// Across several monitors, each monitor keeps a page of its own, so one can show a whiteboard while another shows the live desktop. Off,
    /// the default, every monitor shows the same page.
    /// </summary>
    public bool PagePerMonitor { get; init; }

    /// <summary>The monitors taking part while <see cref="UseSeveralMonitors"/> is on.</summary>
    public MonitorsConfig Monitors { get; init; } = new( );

    public bool ShowActiveOutput { get; init; } = true;

    public bool ShowActiveOutputAlways { get; init; }

    public PresentationConfig Normalize( ) => (this with
    {
        Monitors = (Monitors ?? new( )).Normalize( ),
        PaletteLanding = Enum.IsDefined( PaletteLanding ) ? PaletteLanding : PaletteLandingStyle.Rocket,
        PaletteScale = ConfigValues.Clamp( PaletteScale, PaletteScaleLimits.Minimum, PaletteScaleLimits.Maximum, PaletteScaleLimits.Default ),
        PaletteRows = Math.Clamp( PaletteRows, PaletteRowLimits.Minimum, PaletteRowLimits.Maximum ),
        DefaultMode = Enum.IsDefined( DefaultMode ) ? DefaultMode : OverlayMode.Transparent,
        FloatingBadgePosition = Enum.IsDefined( FloatingBadgePosition ) ? FloatingBadgePosition : BadgePosition.TopLeft,
        ColorProfile = Enum.IsDefined( ColorProfile ) ? ColorProfile : ColorProfile.Normal,
        StatusBarPosition = Enum.IsDefined( StatusBarPosition ) ? StatusBarPosition : BadgePosition.BottomLeft,
        StatusBarFontSize = StatusBarNames.Finite( StatusBarFontSize, StatusBarNames.DefaultFontSize ),
        StatusBarPadding = StatusBarNames.Finite( StatusBarPadding, StatusBarNames.DefaultPadding ),
        StatusBarDotRadius = StatusBarNames.Finite( StatusBarDotRadius, StatusBarNames.DefaultDotRadius ),
        StatusBarBackground = HexColors.Normalize( StatusBarBackground ),
        StatusBarText = HexColors.Normalize( StatusBarText ),
        StatusBarFontFamily = ZoomPillNames.Family( StatusBarFontFamily ),
        ZoomPillPosition = Enum.IsDefined( ZoomPillPosition ) ? ZoomPillPosition : BadgePosition.BottomRight,
        ZoomPillFontSize = ZoomPillNames.FontSize( ZoomPillFontSize ),
        ZoomPillPadding = ZoomPillNames.Padding( ZoomPillPadding ),
        ZoomPillBackground = HexColors.Normalize( ZoomPillBackground ),
        ZoomPillText = HexColors.Normalize( ZoomPillText ),
        ZoomPillFontFamily = ZoomPillNames.Family( ZoomPillFontFamily ),
        HelpFontSize = StatusBarNames.Finite( HelpFontSize, HelpOverlayNames.DefaultFontSize ),
        HelpLineHeight = StatusBarNames.Finite( HelpLineHeight, HelpOverlayNames.DefaultLineHeight ),
        HelpPadding = StatusBarNames.Finite( HelpPadding, 0 ),
        HelpBorderWidth = StatusBarNames.Finite( HelpBorderWidth, HelpOverlayNames.DefaultBorderWidth ),
        HelpBackground = HexColors.Normalize( HelpBackground ),
        HelpBorderColor = HexColors.Normalize( HelpBorderColor ),
        HelpTextColor = HexColors.Normalize( HelpTextColor ),
        SpotlightMagnification = SpotlightValues.NormalizeMagnification( SpotlightMagnification ),
        SpotlightDimOpacity = ConfigValues.Clamp( SpotlightDimOpacity, SpotlightValues.MinimumDimOpacity, SpotlightValues.MaximumDimOpacity,
            SpotlightValues.DefaultDimOpacity ),
        SpotlightFeather = ConfigValues.Clamp( SpotlightFeather, SpotlightValues.MinimumFeather, SpotlightValues.MaximumFeather,
            SpotlightValues.DefaultFeather ),
        PreferredOutput = string.IsNullOrWhiteSpace( PreferredOutput ) ? null : PreferredOutput.Trim( ),
        PaletteNoticeMs = PaletteNoticeLimits.Normalize( PaletteNoticeMs )
    })
    .WithNormalizedMessages( )
    .WithNormalizedLaser( )
    .WithNormalizedPresenter( )
    .WithNormalizedTimer( );
}

public sealed record CaptureConfig
{
    public bool Enabled { get; init; } = true;

    public string ScreenshotDirectory { get; init; } = "~/Pictures";

    /// <summary>A saved screenshot's name: {scene} and {page} are the shown page's name, {board} its board's, with date and time tokens.</summary>
    public string FilenameTemplate { get; init; } = "screenshot_%Y-%m-%d_%H%M%S";

    /// <summary>
    /// A saved PDF's name, with the same date and time tokens: {scene} is what it holds, "Whiteboard - Page 2" for a page, the board's name for a
    /// board, the session's for every board; {board} the board's name, or "all boards"; {page} the page's name, or "all pages".
    /// </summary>
    public string PdfFilenameTemplate { get; init; } = "{scene}_%Y-%m-%d_%H%M%S";

    public string Format { get; init; } = "png";

    public bool CopyToClipboard { get; init; } = true;

    /// <summary>Review native region screenshots before delivery; explicit region review always reviews.</summary>
    public bool RegionReview { get; init; } = true;

    /// <summary>Include committed drawings in screenshots and start region review with its drawings toggle on.</summary>
    public bool IncludeDrawings { get; init; } = true;

    /// <summary>The region picker's chip by the pointer: its position before a drag, then the size of the region or window it would pick.</summary>
    public bool ShowRegionSizeReadout { get; init; } = true;

    /// <summary>The region picker's one-line key legend, shown until the first drag.</summary>
    public bool ShowRegionLegend { get; init; } = true;

    /// <summary>A magnified pixel loupe beside the pointer while a region is dragged in the region picker.</summary>
    public bool ShowRegionLoupe { get; init; }

    public bool ExitAfterCapture { get; init; }

    public bool AllowPortalFallback { get; init; } = true;

    /// <summary>Whether a screen recording takes the screen chosen last time. Off, each recording asks.</summary>
    public bool RememberRecordingScreen { get; init; }

    /// <summary>Tesseract's languages for Copy text from screen, such as eng or eng+deu; each needs its installed language data.</summary>
    public string OcrLanguages { get; init; } = "eng";

    public CaptureConfig Normalize( ) => this with
    {
        ScreenshotDirectory = ConfigValues.Text( ScreenshotDirectory, "~/Pictures" ),
        FilenameTemplate = ConfigValues.Text( FilenameTemplate, "screenshot_%Y-%m-%d_%H%M%S" ),
        PdfFilenameTemplate = ConfigValues.Text( PdfFilenameTemplate, "{scene}_%Y-%m-%d_%H%M%S" ),
        Format = ConfigValues.Text( Format
            .Trim( )
            .TrimStart( '.' )
            .ToLowerInvariant( ), "png" ),
        OcrLanguages = ValidOcrLanguages( OcrLanguages ) ? OcrLanguages.Trim( ) : "eng"
    };

    /// <summary>
    /// Language codes joined by +, each of letters, digits, _ or -, and none starting with -, so a value can never reach Tesseract as
    /// an option. An invalid value falls back to eng.
    /// </summary>
    public static bool ValidOcrLanguages( string? value ) => value is not null &&
                                                             value.Trim( )
                                                                 .Length is > 0 and <= 200 &&
                                                             value
                                                                 .Trim( )
                                                                 .Split( '+' )
                                                                 .All( code => code.Length > 0 &&
                                                                               code[0] != '-' &&
                                                                               code.All( character =>
                                                                                   char.IsAsciiLetterOrDigit( character ) || character is '_' or '-' ) );
}

public sealed record DaemonConfig
{
    public bool Enabled { get; init; } = true;

    public bool Tray { get; init; } = true;

    public string? ToggleShortcut { get; init; }

    public string ActivationSignal { get; init; } = "SIGUSR1";

    public int ActivationDebounceMs { get; init; } = DaemonLimits.DefaultActivationDebounceMs;

    /// <summary>Off by default: an automatic check contacts the release feed, then the source repository if needed.</summary>
    public bool UpdateCheck { get; init; }

    /// <summary>On by default, as in Wayscriber: an automatic check also shows a desktop notification for a newer release once.</summary>
    public bool UpdateNotify { get; init; } = true;

    public int UpdateCheckHours { get; init; } = DaemonLimits.DefaultUpdateCheckHours;

    /// <summary>Empty selects the default GitHub releases endpoint. Invalid URLs fail closed at the feed boundary.</summary>
    public string UpdateFeedUrl { get; init; } = "";

    public bool UpdateIncludePreReleases { get; init; }

    public DaemonConfig Normalize( ) => this with
    {
        ToggleShortcut = global::SharpMarker.Config.ToggleShortcut.Normalize( ToggleShortcut ),
        ActivationSignal = ConfigValues
            .Text( ActivationSignal, "SIGUSR1" )
            .ToUpperInvariant( ),
        ActivationDebounceMs = Math.Clamp( ActivationDebounceMs, 0, DaemonLimits.MaximumActivationDebounceMs ),
        UpdateCheckHours = Math.Clamp( UpdateCheckHours, DaemonLimits.MinimumUpdateCheckHours, DaemonLimits.MaximumUpdateCheckHours ),
        UpdateFeedUrl = UpdateFeedUrl?.Trim( ) ?? ""
    };
}

public sealed record PerformanceConfig
{
    public bool PreferFractionalScaling { get; init; } = true;

    public int BufferCount { get; init; } = PerformanceLimits.DefaultBufferCount;

    public bool UseFrameCallbacks { get; init; } = true;

    public bool LockShmPages { get; init; }

    public bool EnableAntialiasing { get; init; } = true;

    public PerformanceConfig Normalize( ) => this with
    {
        BufferCount = Math.Clamp( BufferCount, PerformanceLimits.MinimumBufferCount, PerformanceLimits.MaximumBufferCount )
    };
}

/// <summary>
/// The input HUD shows the keys, chords and mouse buttons the overlay receives as chips that fade, for screencasts and teaching. It is
/// off by default; Ctrl+Shift+K turns it on or off while the overlay runs.
/// </summary>
public sealed record InputHudConfig
{
    public bool Enabled { get; init; }

    public InputHudPosition Position { get; init; } = InputHudPosition.BottomCenter;

    public bool ShowMouse { get; init; } = true;

    /// <summary>Show bare Ctrl, Shift, Alt and Super presses as chips; off preserves the original chord-only HUD.</summary>
    public bool ShowBareModifiers { get; init; }

    public int DisplayMs { get; init; } = InputHudLimits.DefaultDisplayMs;

    public int FadeMs { get; init; } = InputHudLimits.DefaultFadeMs;

    public float FontSize { get; init; } = InputHudLimits.DefaultFontSize;

    public int MaxEntries { get; init; } = InputHudLimits.DefaultMaxEntries;

    public bool CombineRepeats { get; init; } = true;

    public InputHudConfig Normalize( ) => this with
    {
        Position = Enum.IsDefined( Position ) ? Position : InputHudPosition.BottomCenter,
        DisplayMs = Math.Clamp( DisplayMs, InputHudLimits.MinimumDisplayMs, InputHudLimits.MaximumDisplayMs ),
        FadeMs = Math.Clamp( FadeMs, 0, InputHudLimits.MaximumFadeMs ),
        FontSize = ConfigValues.Clamp( FontSize, InputHudLimits.MinimumFontSize, InputHudLimits.MaximumFontSize, InputHudLimits.DefaultFontSize ),
        MaxEntries = Math.Clamp( MaxEntries, InputHudLimits.MinimumMaxEntries, InputHudLimits.MaximumMaxEntries )
    };
}

public sealed record PassthroughConfig
{
    public PassthroughChip Chip { get; init; } = PassthroughChip.Full;

    public PassthroughChipPosition ChipPosition { get; init; } = PassthroughChipPosition.Top;

    public PassthroughDrawTool DrawTool { get; init; } = PassthroughDrawTool.Pen;

    /// <summary>Whether entering passthrough says where input goes and how to leave.</summary>
    public bool Notice { get; init; } = true;

    public PassthroughConfig Normalize( ) => this with
    {
        Chip = Enum.IsDefined( Chip ) ? Chip : PassthroughChip.Full,
        ChipPosition = Enum.IsDefined( ChipPosition ) ? ChipPosition : PassthroughChipPosition.Top,
        DrawTool = Enum.IsDefined( DrawTool ) ? DrawTool : PassthroughDrawTool.Pen
    };
}

public sealed record LoggingConfig
{
    public LogLevel MinimumLevel { get; init; } = LogLevel.Information;

    public bool FileEnabled { get; init; } = true;

    public LoggingConfig Normalize( ) => this with { MinimumLevel = Enum.IsDefined( MinimumLevel ) ? MinimumLevel : LogLevel.Information };
}
