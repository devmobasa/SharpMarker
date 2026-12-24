using SharpMarker.Config;

namespace SharpMarker.TestSupport;

/// <summary>Test-only locale derived from every English area at construction; no parallel list of members is maintained.</summary>
internal static class PseudoLocale
{
    internal const string Language = "qps-ploc";

    internal static string Expand( string english ) => "[!! " + english.Replace( 'e', 'ë' ).Replace( 'a', 'å' ) + " !!]";

    internal static UiText Text { get; } = Transformed( Language, Expand );

    /// <summary>Every English area built with <paramref name="transform"/>, as the pseudo-locale and the wording tests build them.</summary>
    internal static UiText Transformed( string language, Func<string, string> transform ) =>
        new( language, new EnglishCommandText( transform ), TransformedText.Of( PanelText.English, transform ) )
        {
            Platform = new EnglishPlatformNoticesText( transform ),
            Configuration = new EnglishConfigurationNoticesText( transform ),
            AppNotices = TransformedText.Of( AppNoticesText.English, transform ),
            Workers = TransformedText.Of( WorkerNoticesText.English, transform ),
            Labels = new EnglishLabelText( transform ),
            Menus = TransformedText.Of( MenuText.English, transform ),
            Refusals = TransformedText.Of( RefusalsText.English, transform ),
            Canvas = TransformedText.Of( CanvasText.English, transform ),
            BoardEditor = TransformedText.Of( BoardEditorText.English, transform ),
            Boards = TransformedText.Of( BoardsText.English, transform ),
            CommandPanel = TransformedText.Of( CommandPanelText.English, transform ),
            ContextMenu = TransformedText.Of( ContextMenuText.English, transform ),
            Properties = TransformedText.Of( PropertiesText.English, transform ),
            Picker = TransformedText.Of( PickerText.English, transform ),
            FontPicker = TransformedText.Of( FontPickerText.English, transform ),
            Shortcuts = TransformedText.Of( ShortcutsText.English, transform ),
            Capture = TransformedText.Of( CaptureText.English, transform ),
            Tour = TransformedText.Of( TourText.English, transform ),
            ChromeNotices = TransformedText.Of( ChromeNoticesText.English, transform ),
            CanvasNotices = TransformedText.Of( CanvasNoticesText.English, transform ),
            StyleNotices = TransformedText.Of( StyleNoticesText.English, transform ),
            RuntimeNotices = TransformedText.Of( RuntimeNoticesText.English, transform ),
            Popup = TransformedText.Of( PopupText.English, transform ),
            ToolbarStyles = TransformedText.Of( ToolbarStylesText.English, transform ),
            Prompt = TransformedText.Of( PromptText.English, transform ),
            Passthrough = TransformedText.Of( PassthroughText.English, transform ),
            Sessions = TransformedText.Of( SessionsText.English, transform ),
            Paint = TransformedText.Of( PaintText.English, transform ),
            Status = TransformedText.Of( StatusText.English, transform ),
            TrayStatus = new EnglishTrayStatusText( transform ),
            Domain = new SharpMarker.Domain.EnglishCaptionsText( transform ),
            Zoom = TransformedText.Of( ZoomText.English, transform ),
            Hud = new EnglishHudText( transform ),
            PenFeel = TransformedText.Of( PenFeelText.English, transform ),
            Feedback = TransformedText.Of( FeedbackText.English, transform ),
            SceneNotices = TransformedText.Of( SceneNoticesText.English, transform ),
            ToolbarNotices = TransformedText.Of( ToolbarNoticesText.English, transform ),
            Toolbar = TransformedText.Of( ToolbarText.English, transform ),
            Radial = new EnglishRadialText( transform ),
            Drag = TransformedText.Of( DragText.English, transform ),
            Operations = new EnglishOperationText( transform ),
            Ruler = TransformedText.Of( RulerText.English, transform ),
            Find = TransformedText.Of( FindText.English, transform ),
            Eyedropper = TransformedText.Of( EyedropperText.English, transform ),
            SessionActions = TransformedText.Of( SessionActionsText.English, transform ),
            HostNotices = TransformedText.Of( HostNoticesText.English, transform ),
            HostRecovery = TransformedText.Of( HostRecoveryText.English, transform ),
            HostFiles = TransformedText.Of( HostFilesText.English, transform ),
            HostProfile = TransformedText.Of( HostProfileText.English, transform ),
            Decisions = new EnglishDecisionText( transform )
        };
}
