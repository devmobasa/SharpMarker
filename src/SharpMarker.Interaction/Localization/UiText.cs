using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>A surface with its own reason for refusing commands.</summary>
internal interface ILocalizedCommandRefusal : ISurface
{
    string CommandRefusal( UiText text );
}

/// <summary>An immutable runtime snapshot. Existing surface contexts reach it through their runtime owner.</summary>
public sealed record UiText( string Language, CommandText Commands, PanelText Panels )
{
    public required PlatformNoticesText Platform { get; init; }

    public required ConfigurationNoticesText Configuration { get; init; }

    public required AppNoticesText AppNotices { get; init; }

    public required WorkerNoticesText Workers { get; init; }

    public required LabelText Labels { get; init; }

    public required MenuText Menus { get; init; }

    public required RefusalsText Refusals { get; init; }

    public required CanvasText Canvas { get; init; }

    public required BoardEditorText BoardEditor { get; init; }

    public required BoardsText Boards { get; init; }

    public required CommandPanelText CommandPanel { get; init; }

    public required ContextMenuText ContextMenu { get; init; }

    public required PropertiesText Properties { get; init; }

    public required PickerText Picker { get; init; }

    public required FontPickerText FontPicker { get; init; }

    public required ShortcutsText Shortcuts { get; init; }

    public required CaptureText Capture { get; init; }

    public required TourText Tour { get; init; }

    public required ChromeNoticesText ChromeNotices { get; init; }

    public required CanvasNoticesText CanvasNotices { get; init; }

    public required StyleNoticesText StyleNotices { get; init; }

    public required RuntimeNoticesText RuntimeNotices { get; init; }

    public required PopupText Popup { get; init; }

    public required ToolbarStylesText ToolbarStyles { get; init; }

    public required PromptText Prompt { get; init; }

    public required PassthroughText Passthrough { get; init; }

    public required SessionsText Sessions { get; init; }

    public required PaintText Paint { get; init; }

    public required StatusText Status { get; init; }

    public required TrayStatusText TrayStatus { get; init; }

    public required SharpMarker.Domain.CaptionsText Domain { get; init; }

    public required ZoomText Zoom { get; init; }

    public required HudText Hud { get; init; }

    public required PenFeelText PenFeel { get; init; }

    public required FeedbackText Feedback { get; init; }

    public required SceneNoticesText SceneNotices { get; init; }

    public required ToolbarNoticesText ToolbarNotices { get; init; }

    public required ToolbarText Toolbar { get; init; }

    public required RadialText Radial { get; init; }

    public required DragText Drag { get; init; }

    public ActivityText Activity => Operations.Activity;

    public required OperationText Operations { get; init; }

    public required RulerText Ruler { get; init; }

    public required FindText Find { get; init; }

    public required EyedropperText Eyedropper { get; init; }

    public required SessionActionsText SessionActions { get; init; }

    public required HostNoticesText HostNotices { get; init; }

    public required HostRecoveryText HostRecovery { get; init; }

    public required HostFilesText HostFiles { get; init; }

    public required HostProfileText HostProfile { get; init; }

    public DecisionText Decisions { get; init; } = new EnglishDecisionText( );

    internal string CommandRefusal( ISurface surface ) =>
        surface is ILocalizedCommandRefusal localized ? localized.CommandRefusal( this ) : Feedback.ClosePanel;

    public static UiText English { get; } = new( UiLanguageNames.English, EnglishCommandText.Instance, PanelText.English )
    {
        Platform = new EnglishPlatformNoticesText( ),
        Configuration = new EnglishConfigurationNoticesText( ),
        AppNotices = AppNoticesText.English,
        Workers = WorkerNoticesText.English,
        Labels = new EnglishLabelText( ),
        Menus = MenuText.English,
        Refusals = RefusalsText.English,
        Canvas = CanvasText.English,
        BoardEditor = BoardEditorText.English,
        Boards = BoardsText.English,
        CommandPanel = CommandPanelText.English,
        ContextMenu = ContextMenuText.English,
        Properties = PropertiesText.English,
        Picker = PickerText.English,
        FontPicker = FontPickerText.English,
        Shortcuts = ShortcutsText.English,
        Capture = CaptureText.English,
        Tour = TourText.English,
        ChromeNotices = ChromeNoticesText.English,
        CanvasNotices = CanvasNoticesText.English,
        StyleNotices = StyleNoticesText.English,
        RuntimeNotices = RuntimeNoticesText.English,
        Popup = PopupText.English,
        ToolbarStyles = ToolbarStylesText.English,
        Prompt = PromptText.English,
        Passthrough = PassthroughText.English,
        Sessions = SessionsText.English,
        Paint = PaintText.English,
        Status = StatusText.English,
        TrayStatus = new EnglishTrayStatusText( ),
        Domain = new SharpMarker.Domain.EnglishCaptionsText( ),
        Zoom = ZoomText.English,
        Hud = new EnglishHudText( ),
        PenFeel = PenFeelText.English,
        Feedback = FeedbackText.English,
        SceneNotices = SceneNoticesText.English,
        ToolbarNotices = ToolbarNoticesText.English,
        Toolbar = ToolbarText.English,
        Radial = new EnglishRadialText( ),
        Drag = DragText.English,
        Operations = new EnglishOperationText( ),
        Ruler = RulerText.English,
        Find = FindText.English,
        Eyedropper = EyedropperText.English,
        SessionActions = SessionActionsText.English,
        HostNotices = HostNoticesText.English,
        HostRecovery = HostRecoveryText.English,
        HostFiles = HostFilesText.English,
        HostProfile = HostProfileText.English
    };

    public static UiText SimplifiedChinese { get; } = new( UiLanguageNames.SimplifiedChinese,
        new SimplifiedChineseCommandText( ), PanelText.SimplifiedChinese )
    {
        Platform = new SimplifiedChinesePlatformNoticesText( ),
        Configuration = new SimplifiedChineseConfigurationNoticesText( ),
        AppNotices = AppNoticesText.SimplifiedChinese,
        Workers = WorkerNoticesText.SimplifiedChinese,
        Labels = new SimplifiedChineseLabelText( ),
        Menus = MenuText.SimplifiedChinese,
        Refusals = RefusalsText.SimplifiedChinese,
        Canvas = CanvasText.SimplifiedChinese,
        BoardEditor = BoardEditorText.SimplifiedChinese,
        Boards = BoardsText.SimplifiedChinese,
        CommandPanel = CommandPanelText.SimplifiedChinese,
        ContextMenu = ContextMenuText.SimplifiedChinese,
        Properties = PropertiesText.SimplifiedChinese,
        Picker = PickerText.SimplifiedChinese,
        FontPicker = FontPickerText.SimplifiedChinese,
        Shortcuts = ShortcutsText.SimplifiedChinese,
        Capture = CaptureText.SimplifiedChinese,
        Tour = TourText.SimplifiedChinese,
        ChromeNotices = ChromeNoticesText.SimplifiedChinese,
        CanvasNotices = CanvasNoticesText.SimplifiedChinese,
        StyleNotices = StyleNoticesText.SimplifiedChinese,
        RuntimeNotices = RuntimeNoticesText.SimplifiedChinese,
        Popup = PopupText.SimplifiedChinese,
        ToolbarStyles = ToolbarStylesText.SimplifiedChinese,
        Prompt = PromptText.SimplifiedChinese,
        Passthrough = PassthroughText.SimplifiedChinese,
        Sessions = SessionsText.SimplifiedChinese,
        Paint = PaintText.SimplifiedChinese,
        Status = StatusText.SimplifiedChinese,
        TrayStatus = new SimplifiedChineseTrayStatusText( ),
        Domain = new SharpMarker.Domain.SimplifiedChineseCaptionsText( ),
        Zoom = ZoomText.SimplifiedChinese,
        Hud = new SimplifiedChineseHudText( ),
        PenFeel = PenFeelText.SimplifiedChinese,
        Feedback = FeedbackText.SimplifiedChinese,
        SceneNotices = SceneNoticesText.SimplifiedChinese,
        ToolbarNotices = ToolbarNoticesText.SimplifiedChinese,
        Toolbar = ToolbarText.SimplifiedChinese,
        Radial = new SimplifiedChineseRadialText( ),
        Drag = DragText.SimplifiedChinese,
        Operations = new SimplifiedChineseOperationText( ),
        Ruler = RulerText.SimplifiedChinese,
        Find = FindText.SimplifiedChinese,
        Eyedropper = EyedropperText.SimplifiedChinese,
        SessionActions = SessionActionsText.SimplifiedChinese,
        HostNotices = HostNoticesText.SimplifiedChinese,
        HostRecovery = HostRecoveryText.SimplifiedChinese,
        HostFiles = HostFilesText.SimplifiedChinese,
        HostProfile = HostProfileText.SimplifiedChinese,
        Decisions = new SimplifiedChineseDecisionText( )
    };
}
