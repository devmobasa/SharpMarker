using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

/// <summary>Where a scene image import takes its pixels from.</summary>
public enum ImageImportSource
{
    FileChooser,
    Clipboard,
    RetrySceneImage,
    RetryObjectImage
}

public enum ShapeClipboardAction
{
    Copy,
    Cut,
    CopyAsImage,
    CopyAsMarkdown,
    Paste,
    PasteAsNotes,
    InsertImage,
    CaptureRegion
}

/// <summary>Whether disabled capture in config refuses the command, and with which text.</summary>
public enum CaptureGate
{
    None,
    Screenshot,
    PngExport,
    PdfExport,
    MarkdownExport,
    SvgExport
}

/// <summary>
/// Explicit metadata for a command that starts an operation: the slot and request it starts and how availability treats it.
/// It replaces behaviour that dispatch and availability inferred from command-name prefixes and substrings.
/// </summary>
public abstract record OperationCommand( OperationSlot Slot )
{
    /// <summary>A held gesture or a running document operation refuses the command before its selection checks.</summary>
    public bool NeedsFinishedCanvas { get; init; } = true;

    /// <summary>The request waits for the user's choice of a file or region.</summary>
    public bool Choosing { get; init; }

    public CaptureGate Gate { get; init; }

    internal bool UsesDrawingFilesOrClipboard => this is ExportCommand or ReviewCommand or PdfCommand or SvgCommand or MarkdownCommand or
        ReplayCommand or ImageImportCommand or PdfImportCommand or
        ShapeClipboardCommand { Action: not ShapeClipboardAction.CopyAsMarkdown };
}

/// <summary>A screenshot of an area ("full", "window", "region" or "monitors") delivered to a sink ("default", "clipboard" or "file").</summary>
public sealed record CaptureCommand( string Area, string Sink ) : OperationCommand( OperationSlot.Capture )
{
    public bool ProblemReport { get; init; }
}

/// <param name="AlsoSave">Copy the image and save it as a file too, as <c>copy_and_save_canvas_png</c> does.</param>
public sealed record ExportCommand( bool Annotated, bool Clipboard, bool AlsoSave = false ) : OperationCommand( OperationSlot.Export );

/// <summary>What a PDF holds: the page shown, the shown board's pages, or every board's.</summary>
public enum PdfScope
{
    Page,
    Board,
    All
}

/// <summary>The page shown, its board's pages or every board's, saved as a PDF of a page each.</summary>
public sealed record PdfCommand( PdfScope Scope ) : OperationCommand( OperationSlot.Export );

/// <summary>Every page of the current board, saved as a Markdown folder with pictures.</summary>
public sealed record MarkdownCommand( ) : OperationCommand( OperationSlot.Export );

/// <summary>The page shown or its board's pages, saved as an SVG file each.</summary>
public sealed record SvgCommand( bool WholeBoard ) : OperationCommand( OperationSlot.Export );

/// <summary>The page's replay saved as a video; it runs in the background for as long as encoding takes.</summary>
public sealed record ReplayCommand( ReplayFormat Format ) : OperationCommand( OperationSlot.ReplayExport );

public sealed record ReviewCommand( bool Annotated ) : OperationCommand( OperationSlot.Review );

public sealed record ImageImportCommand( ImageImportSource Source ) : OperationCommand( OperationSlot.Import );

/// <summary>A chosen PDF opened as a new board of picture pages.</summary>
public sealed record PdfImportCommand( ) : OperationCommand( OperationSlot.PdfImport );

/// <summary>A screen recording starting: the desktop may ask which screen, so the overlay steps aside until the first frame.</summary>
public sealed record RecordingStartCommand( ) : OperationCommand( OperationSlot.RecordingStart );

/// <summary>A recording stopped and saved, or one left by a crash recovered.</summary>
public sealed record RecordingFinishCommand( bool Recover ) : OperationCommand( OperationSlot.RecordingFinish );

public sealed record ShapeClipboardCommand( ShapeClipboardAction Action ) : OperationCommand( OperationSlot.ShapeClipboard );

/// <summary>The operation metadata of every command that starts one, keyed by its exact command name.</summary>
internal static class OperationCommands
{
    private static readonly IReadOnlyDictionary<string, OperationCommand> ByName = new Dictionary<string, OperationCommand>( StringComparer.Ordinal )
    {
        [CommandNames.ReviewCanvasPng] = new ReviewCommand( Annotated: false ) { Gate = CaptureGate.PngExport },
        [CommandNames.ReviewAnnotatedScreenPng] = new ReviewCommand( Annotated: true ) { Gate = CaptureGate.PngExport },
        [CommandNames.SaveCanvasPng] = new ExportCommand( Annotated: false, Clipboard: false ) { Gate = CaptureGate.PngExport },
        [CommandNames.CopyCanvasPng] = new ExportCommand( Annotated: false, Clipboard: true ) { Gate = CaptureGate.PngExport },
        [CommandNames.CopyAndSaveCanvasPng] = new ExportCommand( Annotated: false, Clipboard: true, AlsoSave: true ) { Gate = CaptureGate.PngExport },
        [CommandNames.SaveAnnotatedScreenPng] = new ExportCommand( Annotated: true, Clipboard: false ) { Gate = CaptureGate.PngExport },
        [CommandNames.CopyAnnotatedScreenPng] = new ExportCommand( Annotated: true, Clipboard: true ) { Gate = CaptureGate.PngExport },
        [CommandNames.SaveScenePdf] = new PdfCommand( PdfScope.Page ) { Gate = CaptureGate.PdfExport },
        [CommandNames.SaveBoardMarkdown] = new MarkdownCommand( ) { Gate = CaptureGate.MarkdownExport },
        [CommandNames.SaveBoardPdf] = new PdfCommand( PdfScope.Board ) { Gate = CaptureGate.PdfExport },
        [CommandNames.SaveAllScenesPdf] = new PdfCommand( PdfScope.All ) { Gate = CaptureGate.PdfExport },
        [CommandNames.ExportSvgPage] = new SvgCommand( WholeBoard: false ) { Gate = CaptureGate.SvgExport },
        [CommandNames.ExportSvgBoard] = new SvgCommand( WholeBoard: true ) { Gate = CaptureGate.SvgExport },
        [CommandNames.ExportReplayMp4] = new ReplayCommand( ReplayFormat.Mp4 ) { Gate = CaptureGate.PngExport },
        [CommandNames.ExportReplayGif] = new ReplayCommand( ReplayFormat.Gif ) { Gate = CaptureGate.PngExport },
        [CommandNames.ReportProblem] = new CaptureCommand( "full", "file" ) { Gate = CaptureGate.Screenshot, ProblemReport = true },
        [CommandNames.CaptureFullScreen] = new CaptureCommand( "full", "default" ) { Gate = CaptureGate.Screenshot },
        [CommandNames.CaptureActiveWindow] = new CaptureCommand( "window", "default" ) { Gate = CaptureGate.Screenshot },
        [CommandNames.CaptureAllMonitors] = new CaptureCommand( TokenNames.Monitors, "default" ) { Gate = CaptureGate.Screenshot },
        [CommandNames.CaptureSelection] = new CaptureCommand( "region", "default" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.CaptureClipboardFull] = new CaptureCommand( "full", "clipboard" ) { Gate = CaptureGate.Screenshot },
        [CommandNames.CaptureFileFull] = new CaptureCommand( "full", "file" ) { Gate = CaptureGate.Screenshot },
        [CommandNames.CaptureClipboardSelection] = new CaptureCommand( "region", "clipboard" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.CaptureFileSelection] = new CaptureCommand( "region", "file" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.CaptureRegionInteractive] = new CaptureCommand( "region", "review" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.CaptureClipboardRegion] = new CaptureCommand( "region", "clipboard" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.CaptureFileRegion] = new CaptureCommand( "region", "file" ) { Gate = CaptureGate.Screenshot, Choosing = true },
        [CommandNames.ImportPdf] = new PdfImportCommand( ) { Choosing = true },
        [CommandNames.ImportImageScene] = new ImageImportCommand( ImageImportSource.FileChooser ) { Choosing = true },
        [CommandNames.PasteImageScene] = new ImageImportCommand( ImageImportSource.Clipboard ),
        [CommandNames.RetrySceneImage] = new ImageImportCommand( ImageImportSource.RetrySceneImage ),

        // Availability does not refuse these early. The clipboard commands refuse a gesture or a running document operation after
        // their selection checks; retrying an object's image is refused by the operation policy when it starts.
        [CommandNames.RetryImageObject] = new ImageImportCommand( ImageImportSource.RetryObjectImage ) { NeedsFinishedCanvas = false },
        [CommandNames.CopyShapes] = new ShapeClipboardCommand( ShapeClipboardAction.Copy ) { NeedsFinishedCanvas = false },
        [CommandNames.CopyAsMarkdown] = new ShapeClipboardCommand( ShapeClipboardAction.CopyAsMarkdown ) { NeedsFinishedCanvas = false },
        [CommandNames.CutShapes] = new ShapeClipboardCommand( ShapeClipboardAction.Cut ) { NeedsFinishedCanvas = false },
        [CommandNames.CopyShapesImage] = new ShapeClipboardCommand( ShapeClipboardAction.CopyAsImage ) { NeedsFinishedCanvas = false },
        [CommandNames.PasteAsNotes] = new ShapeClipboardCommand( ShapeClipboardAction.PasteAsNotes ) { NeedsFinishedCanvas = false },
        [CommandNames.PasteShapes] = new ShapeClipboardCommand( ShapeClipboardAction.Paste ) { NeedsFinishedCanvas = false },
        [CommandNames.InsertImageObject] = new ShapeClipboardCommand( ShapeClipboardAction.InsertImage ) { Choosing = true },
        [CommandNames.CaptureRegionObject] = new ShapeClipboardCommand( ShapeClipboardAction.CaptureRegion ) { Gate = CaptureGate.Screenshot }
    };

    internal static OperationCommand? For( string name ) => ByName.GetValueOrDefault( name );
}
