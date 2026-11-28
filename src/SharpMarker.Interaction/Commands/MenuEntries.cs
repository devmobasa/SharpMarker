using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Localization;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

/// <summary>A menu row: a command, a pane it opens, or a separator; a row for one of several things, such as a board, carries it as its value.</summary>
internal sealed record MenuEntry( string Label, string? Command = null, string? Pane = null, object? Value = null )
{
    /// <summary>The row that goes back a step, at the top of a submenu that covers the menu.</summary>
    internal bool Back { get; init; }

    internal Func<MenuText, string>? Caption { get; init; }

    internal bool Actionable => Command is not null || Pane is not null;
}

internal static class MenuEntries
{
    private static readonly MenuEntry Separator = new( "" );

    // Reference groups and order (parity row 100). Selection, Insert and Sessions are rewrite additions placed beside
    // their closest reference row; Insert holds the reference's root Paste/Import scene rows (Batch D, D-12). About closes
    // the Help group, after Open configurator.
    private static readonly ImmutableArray<MenuEntry> Root =
    [
        new( "", CommandNames.Undo ),
        new( "", CommandNames.Redo ),
        Separator,
        new( "", Pane: TokenNames.Tool ),
        new( "", Pane: TokenNames.Selection ),
        new( "", Pane: TokenNames.Background ),
        new( "", Pane: TokenNames.Present ),
        new( "", Pane: TokenNames.Zoom ),
        Separator,
        new( "", Pane: TokenNames.Scenes ),
        new( "", Pane: TokenNames.Insert ),
        new( "", CommandNames.CaptureClipboardSelection ),
        Separator,
        new( "", Pane: TokenNames.Share ),
        new( "", Pane: TokenNames.Session ),
        Separator,
        new( "", CommandNames.ToggleHelp ),
        new( "", CommandNames.ReplayTour ),
        new( "", CommandNames.OpenConfigurator ),
        new( "", CommandNames.OpenAbout ),
        new( "", CommandNames.OpenCommandPalette ) { Caption = text => text.SearchAllCommands },
        Separator,
        new( "", CommandNames.ClearCanvas ),
        Separator,
        new( "", CommandNames.Exit ),
    ];

    /// <summary>
    /// The pane a pane opens from in the canvas menu: Move to board and Copy to board open from Pages, New board from Board, every other from
    /// the root.
    /// </summary>
    internal static string Parent( string pane ) => pane switch
    {
        ProtocolNames.MovePage or ProtocolNames.CopyPage => "scenes",
        ProtocolNames.NewBoard => "background",
        _ => "root"
    };

    /// <summary>
    /// The boards, pinned first, to open; then the board commands, with Use board appearance only on a page that keeps its own colour.
    /// </summary>
    private static IReadOnlyList<MenuEntry> Boards( Document document ) =>
    [
        .. document
            .ListedBoards( )
            .Select( board => new MenuEntry( board.Name, CommandNames.SwitchBoard, Value: board.Id ) ),
        Separator,
        new( "", Pane: ProtocolNames.NewBoard ),
        .. Commands( CommandNames.EditBoard, CommandNames.RenameBoard, CommandNames.DuplicateBoard, CommandNames.PinBoard ),
        .. document.Active.Background is TransparentBackground or BoardBackground ? Commands( CommandNames.UseBoardLook ) : [],
        .. Commands( CommandNames.DeleteBoard, CommandNames.RestoreDeletedBoard )
    ];

    /// <summary>The shown page's commands, with the other boards it can be moved or copied to one step further in, when there are any.</summary>
    private static IReadOnlyList<MenuEntry> Pages( Document? document ) =>
    [
        .. Commands( CommandNames.PreviousScene, CommandNames.NextScene, CommandNames.NewScene, CommandNames.DuplicateScene, CommandNames.RenameScene,
            CommandNames.DeleteScene, CommandNames.MoveSceneEarlier, CommandNames.MoveSceneLater, CommandNames.RestoreDeletedScene ),
        .. document?.Boards.Length > 1
            ? [new MenuEntry( "", Pane: ProtocolNames.MovePage ), new MenuEntry( "", Pane: ProtocolNames.CopyPage )]
            : Array.Empty<MenuEntry>( ),
        .. Commands( CommandNames.ImportImageScene, CommandNames.PasteImageScene, CommandNames.RetrySceneImage )
    ];

    /// <summary>
    /// The other boards, to move or copy the shown page to, or <paramref name="subject"/>, a page of the boards panel; its rows then name it.
    /// </summary>
    private static IReadOnlyList<MenuEntry> Targets( Document document, string command, object? subject )
    {
        // A page named but gone, deleted while its menu was open, has nowhere to go: the shown page is never put in its place.
        var page = subject is SceneId id ? document.Scenes.FirstOrDefault( item => item.Id == id ) : document.Active;

        return page is null
            ? []
            :
            [
                .. document
                    .ListedBoards( )
                    .Where( board => board.Id != page.Board )
                    .Select( board => new MenuEntry( board.Name, command, Value: subject is SceneId ? new PageTransfer( page.Id, board.Id ) : board.Id ) )
            ];
    }

    /// <summary>A board's own menu in the boards panel; Delete asks once more, one step in, and the live desktop's board has none.</summary>
    private static IReadOnlyList<MenuEntry> BoardActions( Document document, BoardId id )
    {
        var board = document.FindBoard( id );

        return board is null
            ? []
            :
            [
                new( "", CommandNames.RenameBoard, Value: id ) { Caption = static text => text.Rename },
                new( "", CommandNames.EditBoard, Value: id ) { Caption = static text => text.EditBoard },
                new( "", CommandNames.DuplicateBoard, Value: id ) { Caption = static text => text.DuplicateBoard },
                new( "", CommandNames.PinBoard, Value: id ) { Caption = text => board.Pinned ? text.Unpin : text.PinToTop },
                new( "", CommandNames.MoveBoardEarlier, Value: id ) { Caption = static text => text.MoveUp },
                new( "", CommandNames.MoveBoardLater, Value: id ) { Caption = static text => text.MoveDown },
                .. id == BoardId.Overlay ? Array.Empty<MenuEntry>( ) :
                    [Separator, new MenuEntry( "", Pane: ProtocolNames.DeleteBoard ) { Caption = static text => text.DeleteMore }]
            ];
    }

    /// <summary>The one row that deletes a board, naming what goes with it; Escape or Back keeps it.</summary>
    private static IReadOnlyList<MenuEntry> DeleteBoard( Document document, BoardId id )
    {
        var count = document
            .PagesOf( id )
            .Count( );

        var name = document.FindBoard( id )
                       ?.Name ??
                   "";

        return
        [
            new( "", CommandNames.DeleteBoard, Value: id ) { Caption = text => text.DeleteBoard( name, count ) }
        ];
    }

    /// <summary>A page's own menu in the boards panel; Use board appearance shows only on a page that keeps its own colour.</summary>
    private static IReadOnlyList<MenuEntry> PageActions( Document document, SceneId id )
    {
        var page = document.Scenes.FirstOrDefault( item => item.Id == id );

        return page is null
            ? []
            :
            [
                new( "", CommandNames.RenameScene, Value: id ) { Caption = static text => text.Rename },
                new( "", CommandNames.DuplicateScene, Value: id ) { Caption = static text => text.Duplicate },
                new( "", CommandNames.MoveSceneEarlier, Value: id ) { Caption = static text => text.MoveEarlier },
                new( "", CommandNames.MoveSceneLater, Value: id ) { Caption = static text => text.MoveLater },
                .. document.Boards.Length > 1
                    ? [new MenuEntry( "", Pane: ProtocolNames.MovePage ), new MenuEntry( "", Pane: ProtocolNames.CopyPage )]
                    : Array.Empty<MenuEntry>( ),
                .. page.Background is TransparentBackground or BoardBackground
                    ? [new MenuEntry( "", CommandNames.UseBoardLook, Value: id ) { Caption = static text => text.UseBoardAppearance }]
                    : Array.Empty<MenuEntry>( ),
                Separator,
                new( "", CommandNames.DeleteScene, Value: id ) { Caption = static text => text.Delete }
            ];
    }

    /// <summary>
    /// A pane's rows. <paramref name="subject"/> is the board or page a boards-panel menu is for: its own menu, Delete for a board, and Move to
    /// or Copy to board for a page. New board offers <paramref name="definitions"/>, the built-in ones and the configured templates.
    /// </summary>
    internal static IReadOnlyList<MenuEntry> For( string pane, MenuText text, Document? document = null, object? subject = null,
        IReadOnlyList<Board>? definitions = null )
    {
        return [.. Entries( pane, document, subject, definitions ).Select( entry => WithCaption( entry, text ) )];
    }

    private static MenuEntry WithCaption( MenuEntry entry, MenuText text )
    {
        if ( entry.Caption is { } build )
        {
            return entry with { Label = build( text ) };
        }

        if ( entry.Pane is { } id && text.Panes.TryGetValue( id, out var caption ) )
        {
            return entry with { Label = caption };
        }

        if ( entry is { Command: CommandNames.NewBoard, Value: Board board } && IsShippedTemplate( board ) &&
             text.BoardTemplates.TryGetValue( board.Id, out var template ) )
        {
            return entry with { Label = template };
        }

        return entry;
    }

    private static bool IsShippedTemplate( Board board ) => BoardTemplates.Definitions.Any( shipped => ReferenceEquals( shipped, board ) );

    private static IReadOnlyList<MenuEntry> Entries( string pane, Document? document, object? subject, IReadOnlyList<Board>? definitions ) =>
        pane switch
        {
            TokenNames.Root => Root,
            TokenNames.Background when document is not null => Boards( document ),
            TokenNames.Scenes => Pages( document ),
            ProtocolNames.MovePage when document is not null => Targets( document, CommandNames.MovePageToBoard, subject ),
            ProtocolNames.CopyPage when document is not null => Targets( document, CommandNames.CopyPageToBoard, subject ),
            ProtocolNames.BoardActions when document is not null && subject is BoardId board => BoardActions( document, board ),
            ProtocolNames.DeleteBoard when document is not null && subject is BoardId board => DeleteBoard( document, board ),
            ProtocolNames.PageActions when document is not null && subject is SceneId page => PageActions( document, page ),
            ProtocolNames.NewBoard =>
                [.. (definitions ?? BoardTemplates.Definitions).Select( board => new MenuEntry( board.Name, CommandNames.NewBoard, Value: board ) )],
            TokenNames.Tool => Commands( CommandNames.EnterSelectMode, CommandNames.EnterPenMode, CommandNames.ToggleShapePen,
                CommandNames.ToggleNumberedArrows, CommandNames.RestartArrowLabels, CommandNames.EnterHighlighterMode, CommandNames.EnterCalloutMode,
                CommandNames.EnterObjectEraserMode, CommandNames.ToggleEraserMode, CommandNames.EnterTextMode, CommandNames.EnterStickyNoteMode,
                CommandNames.EnterLineMode, CommandNames.EnterArrowMode, CommandNames.EnterRectangleMode, CommandNames.EnterEllipseMode,
                CommandNames.EnterTriangleMode, CommandNames.EnterParallelogramMode, CommandNames.EnterRhombusMode, CommandNames.EnterPolygonMode,
                CommandNames.EnterFreeformPolygonMode, CommandNames.EnterRedactionMode, CommandNames.RestartCalloutNumbers,
                CommandNames.CycleArrowStyle, CommandNames.CycleBlurStyle, CommandNames.ToggleFill ),
            TokenNames.Session => Commands( CommandNames.OpenSessionPanel, CommandNames.SaveSession, CommandNames.SaveSanitizedCopy ),
            TokenNames.Insert => Commands( CommandNames.EnterStickyNoteMode, CommandNames.InsertImageObject, CommandNames.CaptureRegionObject,
                CommandNames.PasteShapes, CommandNames.PasteAsNotes, CommandNames.PasteImageScene, CommandNames.ImportImageScene, CommandNames.ImportPdf ),
            TokenNames.Selection => Commands( CommandNames.CopyShapes, CommandNames.CutShapes, CommandNames.PasteShapes, CommandNames.CopyShapesImage,
                CommandNames.CopyAsMarkdown, CommandNames.ToggleCheckbox,
                CommandNames.OpenSelectionProperties, CommandNames.RotateSelectionClockwise, CommandNames.RotateSelectionCounterclockwise,
                CommandNames.ResetSelectionRotation, CommandNames.AlignLeft, CommandNames.AlignCenter, CommandNames.AlignRight, CommandNames.AlignTop,
                CommandNames.AlignMiddle, CommandNames.AlignBottom, CommandNames.DistributeHorizontally, CommandNames.DistributeVertically ),
            TokenNames.Present => Commands( CommandNames.ToggleQuickHelp, CommandNames.ToggleLaserPointer, CommandNames.ToggleSpotlight,
                CommandNames.ToggleHighlightPointer, CommandNames.ToggleClickHighlights, CommandNames.TogglePresenterMode, CommandNames.ToggleFocusMode,
                CommandNames.TogglePassthrough,
                CommandNames.ToggleInputHud, CommandNames.CycleInputHudPosition, CommandNames.ToggleMeasure, CommandNames.ReplayDrawing,
                CommandNames.ColorProfileNormal, CommandNames.ColorProfilePrint, CommandNames.ColorProfileHighContrast,
                CommandNames.RenderProfileNext, CommandNames.RenderProfilePrevious, CommandNames.RenderProfileOff,
                CommandNames.ToggleStrokeHalo, CommandNames.ToggleStatusBar,
                CommandNames.ToggleFloatingBadge, CommandNames.ToggleZoomChip, CommandNames.TogglePresenterTimer, CommandNames.ToggleSmartGuides,
                CommandNames.RecordScreen, CommandNames.RecoverRecording, CommandNames.DiscardRecording, CommandNames.ShowWaitingMessages ),
            TokenNames.Zoom => Commands( CommandNames.ToggleFreeze, CommandNames.ZoomIn, CommandNames.ZoomOut, CommandNames.ResetZoom,
                CommandNames.ResetCanvasPosition, CommandNames.ToggleZoomLock, CommandNames.RefreshZoomCapture ),
            TokenNames.Share => Commands( CommandNames.SaveCanvasPng, CommandNames.CopyCanvasPng, CommandNames.CopyAndSaveCanvasPng,
                CommandNames.SaveAnnotatedScreenPng, CommandNames.CopyAnnotatedScreenPng, CommandNames.SaveScenePdf,
                CommandNames.SaveBoardPdf, CommandNames.SaveBoardMarkdown,
                CommandNames.SaveAllScenesPdf, CommandNames.ExportSvgPage, CommandNames.ExportSvgBoard, CommandNames.ExportReplayMp4,
                CommandNames.ExportReplayGif, CommandNames.ReviewCanvasPng,
                CommandNames.ReviewAnnotatedScreenPng, CommandNames.CaptureFullScreen,
                CommandNames.CaptureActiveWindow, CommandNames.CaptureSelection, CommandNames.CaptureRegionInteractive, CommandNames.CopyTextFromScreen,
                CommandNames.CopyAsMarkdown ),
            _ => []
        };

    /// <summary>
    /// The leading icon of a menu row, from the toolbar icon family. Rows without a fitting icon keep an empty icon column, so labels
    /// stay aligned; a chosen row without an icon shows a check there instead.
    /// </summary>
    internal static string? Icon( MenuEntry entry, Tool tool ) => entry.Pane switch
    {
        TokenNames.Tool => ToolIcon( tool ),
        TokenNames.Selection => ProtocolNames.MenuSelection,
        TokenNames.Background or ProtocolNames.NewBoard => ProtocolNames.MenuBackground,
        TokenNames.Present => ProtocolNames.ToolLaser,
        TokenNames.Zoom => ProtocolNames.MenuZoom,
        TokenNames.Scenes or ProtocolNames.MovePage or ProtocolNames.CopyPage => ProtocolNames.MenuScenes,
        ProtocolNames.DeleteBoard => "clear",
        TokenNames.Insert => ProtocolNames.MenuInsert,
        TokenNames.Share => ProtocolNames.MenuShare,
        TokenNames.Session => ProtocolNames.MenuSession,
        null => entry.Command is { } command ? CommandIcon( command ) : null,
        _ => null
    };

    internal static string? ToolIcon( Tool tool ) => tool switch
    {
        Tool.Select => CommandIds.ToolSelect,
        Tool.Pen => CommandIds.ToolPen,
        Tool.ShapePen => CommandIds.ToolShapePen,
        Tool.Highlighter => CommandIds.ToolHighlighter,
        Tool.Callout => CommandIds.ToolCallout,
        Tool.Eraser => CommandIds.ToolEraser,
        Tool.Line => CommandIds.ToolLine,
        Tool.Arrow => CommandIds.ToolArrow,
        Tool.Rectangle => CommandIds.ToolRectangle,
        Tool.Ellipse => CommandIds.ToolEllipse,
        Tool.Polygon => CommandIds.ToolPolygon,
        Tool.Text => CommandIds.ToolText,
        Tool.Redaction => CommandIds.ToolRedaction,
        Tool.Image => ProtocolNames.MenuInsert,
        _ => null
    };

    internal static string? CommandIcon( string command ) => command switch
    {
        CommandNames.Undo => ProtocolNames.HistoryUndo,
        CommandNames.Redo => ProtocolNames.HistoryRedo,
        CommandNames.CaptureClipboardSelection
            or CommandNames.CaptureFullScreen
            or CommandNames.CaptureActiveWindow
            or CommandNames.CaptureSelection
            or CommandNames.CaptureRegionObject => ProtocolNames.HistoryCapture,
        CommandNames.OpenCommandPalette => ProtocolNames.MenuSearch,
        CommandNames.ToggleHelp => ProtocolNames.MenuHelp,
        CommandNames.OpenConfigurator => ProtocolNames.MenuSettings,
        CommandNames.OpenAbout => ProtocolNames.MenuAbout,
        CommandNames.ReplayTour => ProtocolNames.MenuReplay,
        CommandNames.ClearCanvas => "clear",
        CommandNames.Exit => ProtocolNames.ChromeExit,
        CommandNames.EnterSelectMode => CommandIds.ToolSelect,
        CommandNames.EnterPenMode => CommandIds.ToolPen,
        CommandNames.ToggleShapePen => CommandIds.ToolShapePen,
        CommandNames.EnterHighlighterMode => CommandIds.ToolHighlighter,
        CommandNames.EnterStampMode => CommandIds.ToolStamp,
        CommandNames.EnterCalloutMode => CommandIds.ToolCallout,
        CommandNames.EnterObjectEraserMode => CommandIds.ToolEraser,
        CommandNames.EnterTextMode => CommandIds.ToolText,
        CommandNames.EnterStickyNoteMode => CommandIds.ToolStickyNote,
        CommandNames.EnterLineMode => CommandIds.ToolLine,
        CommandNames.EnterArrowMode => CommandIds.ToolArrow,
        CommandNames.EnterRectangleMode => CommandIds.ToolRectangle,
        CommandNames.EnterEllipseMode => CommandIds.ToolEllipse,
        CommandNames.EnterPolygonMode => CommandIds.ToolPolygon,
        CommandNames.EnterRedactionMode => CommandIds.ToolRedaction,
        CommandNames.ToggleLaserPointer => ProtocolNames.ToolLaser,
        CommandNames.ToggleSpotlight => ProtocolNames.ToolSpotlight,
        CommandNames.ToggleHighlightPointer => ProtocolNames.ToolHighlightPointer,
        CommandNames.CopyShapes or CommandNames.CopyAsMarkdown or CommandNames.CopyCanvasPng or CommandNames.CopyAnnotatedScreenPng => ProtocolNames.PickerCopy,
        CommandNames.PasteShapes or CommandNames.PasteAsNotes or CommandNames.PasteImageScene => ProtocolNames.PickerPaste,
        CommandNames.RotateSelectionClockwise => ProtocolNames.RotateCw,
        CommandNames.RotateSelectionCounterclockwise => ProtocolNames.RotateCcw,
        CommandNames.ResetSelectionRotation => ProtocolNames.RotateReset,
        CommandNames.ZoomIn => ProtocolNames.MenuZoom,
        CommandNames.NewScene or CommandNames.InsertImageObject or CommandNames.ImportPdf or CommandNames.ImportImageScene => ProtocolNames.MenuInsert,
        CommandNames.SaveCanvasPng
            or CommandNames.SaveAnnotatedScreenPng
            or CommandNames.SaveScenePdf
            or CommandNames.SaveBoardMarkdown
            or CommandNames.SaveBoardPdf
            or CommandNames.ExportSvgPage
            or CommandNames.ExportSvgBoard
            or CommandNames.ExportReplayMp4
            or CommandNames.ExportReplayGif
            or CommandNames.SaveAllScenesPdf => ProtocolNames.MenuShare,
        CommandNames.ReviewCanvasPng or CommandNames.ReviewAnnotatedScreenPng => ProtocolNames.MenuReview,
        CommandNames.OpenSessionPanel => ProtocolNames.MenuSession,
        _ => null
    };

    private static IReadOnlyList<MenuEntry> Commands( params string[] commands ) => commands
        .Select( name => new MenuEntry( "", name ) )
        .ToArray( );
}
