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

    public static UiText English { get; } = new( UiLanguageNames.English, EnglishCommandText.Instance, new EnglishPanelText( ) )
    {
        Platform = new EnglishPlatformNoticesText( ),
        Configuration = new EnglishConfigurationNoticesText( ),
        AppNotices = new EnglishAppNoticesText( ),
        Workers = new EnglishWorkerNoticesText( ),
        Labels = new EnglishLabelText( ),
        Menus = new EnglishMenuText( ),
        Refusals = new EnglishRefusalsText( ),
        Canvas = new EnglishCanvasText( ),
        BoardEditor = new EnglishBoardEditorText( ),
        Boards = new EnglishBoardsText( ),
        CommandPanel = new EnglishCommandPanelText( ),
        ContextMenu = new EnglishContextMenuText( ),
        Properties = new EnglishPropertiesText( ),
        Picker = new EnglishPickerText( ),
        FontPicker = new EnglishFontPickerText( ),
        Shortcuts = new EnglishShortcutsText( ),
        Capture = new EnglishCaptureText( ),
        Tour = new EnglishTourText( ),
        ChromeNotices = new EnglishChromeNoticesText( ),
        CanvasNotices = new EnglishCanvasNoticesText( ),
        StyleNotices = new EnglishStyleNoticesText( ),
        RuntimeNotices = new EnglishRuntimeNoticesText( ),
        Popup = new EnglishPopupText( ),
        ToolbarStyles = new EnglishToolbarStylesText( ),
        Prompt = new EnglishPromptText( ),
        Passthrough = new EnglishPassthroughText( ),
        Sessions = new EnglishSessionsText( ),
        Paint = new EnglishPaintText( ),
        Status = new EnglishStatusText( ),
        TrayStatus = new EnglishTrayStatusText( ),
        Domain = new SharpMarker.Domain.EnglishCaptionsText( ),
        Zoom = new EnglishZoomText( ),
        Hud = new EnglishHudText( ),
        PenFeel = new EnglishPenFeelText( ),
        Feedback = new EnglishFeedbackText( ),
        SceneNotices = new EnglishSceneNoticesText( ),
        ToolbarNotices = new EnglishToolbarNoticesText( ),
        Toolbar = new EnglishToolbarText( ),
        Radial = new EnglishRadialText( ),
        Drag = new EnglishDragText( ),
        Operations = new EnglishOperationText( ),
        Ruler = new EnglishRulerText( ),
        Find = new EnglishFindText( ),
        Eyedropper = new EnglishEyedropperText( ),
        SessionActions = new EnglishSessionActionsText( ),
        HostNotices = new EnglishHostNoticesText( ),
        HostRecovery = new EnglishHostRecoveryText( ),
        HostFiles = new EnglishHostFilesText( ),
        HostProfile = new EnglishHostProfileText( )
    };

    public static UiText SimplifiedChinese { get; } = new( UiLanguageNames.SimplifiedChinese,
        new SimplifiedChineseCommandText( ), new SimplifiedChinesePanelText( ) )
    {
        Platform = new SimplifiedChinesePlatformNoticesText( ),
        Configuration = new SimplifiedChineseConfigurationNoticesText( ),
        AppNotices = new SimplifiedChineseAppNoticesText( ),
        Workers = new SimplifiedChineseWorkerNoticesText( ),
        Labels = new SimplifiedChineseLabelText( ),
        Menus = new SimplifiedChineseMenuText( ),
        Refusals = new SimplifiedChineseRefusalsText( ),
        Canvas = new SimplifiedChineseCanvasText( ),
        BoardEditor = new SimplifiedChineseBoardEditorText( ),
        Boards = new SimplifiedChineseBoardsText( ),
        CommandPanel = new SimplifiedChineseCommandPanelText( ),
        ContextMenu = new SimplifiedChineseContextMenuText( ),
        Properties = new SimplifiedChinesePropertiesText( ),
        Picker = new SimplifiedChinesePickerText( ),
        FontPicker = new SimplifiedChineseFontPickerText( ),
        Shortcuts = new SimplifiedChineseShortcutsText( ),
        Capture = new SimplifiedChineseCaptureText( ),
        Tour = new SimplifiedChineseTourText( ),
        ChromeNotices = new SimplifiedChineseChromeNoticesText( ),
        CanvasNotices = new SimplifiedChineseCanvasNoticesText( ),
        StyleNotices = new SimplifiedChineseStyleNoticesText( ),
        RuntimeNotices = new SimplifiedChineseRuntimeNoticesText( ),
        Popup = new SimplifiedChinesePopupText( ),
        ToolbarStyles = new SimplifiedChineseToolbarStylesText( ),
        Prompt = new SimplifiedChinesePromptText( ),
        Passthrough = new SimplifiedChinesePassthroughText( ),
        Sessions = new SimplifiedChineseSessionsText( ),
        Paint = new SimplifiedChinesePaintText( ),
        Status = new SimplifiedChineseStatusText( ),
        TrayStatus = new SimplifiedChineseTrayStatusText( ),
        Domain = new SharpMarker.Domain.SimplifiedChineseCaptionsText( ),
        Zoom = new SimplifiedChineseZoomText( ),
        Hud = new SimplifiedChineseHudText( ),
        PenFeel = new SimplifiedChinesePenFeelText( ),
        Feedback = new SimplifiedChineseFeedbackText( ),
        SceneNotices = new SimplifiedChineseSceneNoticesText( ),
        ToolbarNotices = new SimplifiedChineseToolbarNoticesText( ),
        Toolbar = new SimplifiedChineseToolbarText( ),
        Radial = new SimplifiedChineseRadialText( ),
        Drag = new SimplifiedChineseDragText( ),
        Operations = new SimplifiedChineseOperationText( ),
        Ruler = new SimplifiedChineseRulerText( ),
        Find = new SimplifiedChineseFindText( ),
        Eyedropper = new SimplifiedChineseEyedropperText( ),
        SessionActions = new SimplifiedChineseSessionActionsText( ),
        HostNotices = new SimplifiedChineseHostNoticesText( ),
        HostRecovery = new SimplifiedChineseHostRecoveryText( ),
        HostFiles = new SimplifiedChineseHostFilesText( ),
        HostProfile = new SimplifiedChineseHostProfileText( ),
        Decisions = new SimplifiedChineseDecisionText( )
    };
}

public abstract class PanelText
{
    public abstract string Help { get; }

    public abstract string Commands { get; }

    public abstract string ToolbarHidden { get; }
}

/// <summary>English area values are transformed at construction, so a test locale grows with this implementation.</summary>
public sealed class EnglishPanelText : PanelText
{
    public EnglishPanelText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Help = transform( "Help" );
        ToolbarHidden = transform( "Toolbar hidden" );
        Commands = transform( "Commands" );
    }

    public override string Help { get; }

    public override string ToolbarHidden { get; }

    public override string Commands { get; }
}
