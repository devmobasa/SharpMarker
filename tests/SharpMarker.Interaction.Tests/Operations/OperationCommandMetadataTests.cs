using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Operation commands carry explicit metadata. These tests keep the name rules that dispatch and availability used before as
/// an oracle and require the metadata to give the same answer for every command in the catalogue.
/// </summary>
public sealed class OperationCommandMetadataTests
{
    public static TheoryData<string> CommandNames { get; } = [.. new CommandCatalog( new AppConfig( ), UiText.English.Commands,
         UiText.English.Drag ).All.Select( command => command.Name )];

    [Theory]
    [MemberData( nameof( CommandNames ) )]
    public void MetadataGivesTheAnswerTheNameRulesGave( string name )
    {
        var command = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag ).Get( name );

        Assert.Equal( NameRules( command ), Metadata( command ) );
    }

    [Fact]
    public void EveryShareCommandAndOnlyOperationCommandsHaveMetadata( )
    {
        var commands = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag ).All;

        Assert.All( commands.Where( command => command.Category == "Share" ), command => Assert.NotNull( command.Operation ) );
        Assert.Equal( 40, commands.Count( command => command.Operation is not null ) );
    }

    /// <summary>The request, early refusal, capture switch, deadline and selection rule that the command names implied.</summary>
    private static string NameRules( CommandDef command )
    {
        var name = command.Name;
        if ( name == "report_problem" )
        {
            return Describe( "Problem report", true, CaptureGate.Screenshot, false, false );
        }

        if ( name == "save_board_markdown" )
        {
            return Describe( "Markdown board", true, CaptureGate.MarkdownExport, false, false );
        }

        var service = command.Category == "Share" ||
                      name is "import_image_scene" or "paste_image_scene" or "retry_scene_image" or "retry_image_object" or "import_pdf";
        var clipboard = name is "copy_shapes" or "copy_as_markdown" or "cut_shapes" or "copy_shapes_image" or "paste_shapes" or "paste_as_notes" or
            "insert_image_object" or "capture_region_object";
        var pixel = command.Category == "Share" ||
                    name is "import_image_scene" or "paste_image_scene" or "retry_scene_image" or "insert_image_object" or "capture_region_object"
                        or "import_pdf";

        var gate = name.StartsWith( "capture_", StringComparison.Ordinal ) ? CaptureGate.Screenshot :
            name.EndsWith( "_png", StringComparison.Ordinal ) ? CaptureGate.PngExport :
            name.EndsWith( "_pdf", StringComparison.Ordinal ) && name != "import_pdf" ? CaptureGate.PdfExport :
            name.StartsWith( "export_svg_", StringComparison.Ordinal ) ? CaptureGate.SvgExport :
            name.StartsWith( "export_replay_", StringComparison.Ordinal ) ? CaptureGate.PngExport : CaptureGate.None;

        var unbounded = name is "import_image_scene" or "insert_image_object" or "import_pdf";
        var selectionExempt = name.Contains( "selection", StringComparison.Ordinal ) && name.StartsWith( "capture_", StringComparison.Ordinal );
        var request = service ? ServiceRequest( name ) : clipboard ? "ShapeClipboard " + ClipboardAction( name ) : "none";

        return Describe( request, pixel, gate, unbounded, selectionExempt );
    }

    private static string ServiceRequest( string name )
    {
        if ( name == "import_pdf" )
        {
            return "Pdf import";
        }

        if ( name.StartsWith( "export_replay_", StringComparison.Ordinal ) )
        {
            return "Replay " + (name.EndsWith( "gif", StringComparison.Ordinal ) ? ReplayFormat.Gif : ReplayFormat.Mp4);
        }

        if ( name == "capture_region_interactive" )
        {
            return "Capture region review";
        }

        if ( name.StartsWith( "review_", StringComparison.Ordinal ) )
        {
            return $"Review annotated={name.Contains( "annotated", StringComparison.Ordinal )}";
        }

        if ( name.Contains( "image", StringComparison.Ordinal ) )
        {
            return "Import " +
                   name switch
                   {
                       "paste_image_scene" => ImageImportSource.Clipboard,
                       "retry_image_object" => ImageImportSource.RetryObjectImage,
                       "retry_scene_image" => ImageImportSource.RetrySceneImage,
                       _ => ImageImportSource.FileChooser
                   };
        }

        if ( name.EndsWith( "_pdf", StringComparison.Ordinal ) )
        {
            return "Pdf scope=" +
                   (name.Contains( "all", StringComparison.Ordinal ) ? PdfScope.All :
                       name.Contains( "board", StringComparison.Ordinal ) ? PdfScope.Board : PdfScope.Page);
        }

        if ( name.StartsWith( "export_svg_", StringComparison.Ordinal ) )
        {
            return "Svg whole board=" + name.Contains( "board", StringComparison.Ordinal );
        }

        if ( name.StartsWith( "capture_", StringComparison.Ordinal ) )
        {
            var area = CaptureArea( name );
            var sink = name.Contains( "clipboard", StringComparison.Ordinal ) ? "clipboard" :
                name.Contains( "file", StringComparison.Ordinal ) ? "file" : "default";

            return $"Capture {area} {sink}";
        }

        return $"Export annotated={name.Contains( "annotated", StringComparison.Ordinal )} clipboard={name.StartsWith( "copy", StringComparison.Ordinal )}";
    }

    /// <summary>A screenshot command's area as its name says it: the full screen, a window, all monitors, or else a region.</summary>
    private static string CaptureArea( string name )
    {
        if ( name.Contains( "full", StringComparison.Ordinal ) )
        {
            return "full";
        }

        if ( name.Contains( "window", StringComparison.Ordinal ) )
        {
            return "window";
        }

        return name.Contains( "monitors", StringComparison.Ordinal ) ? "monitors" : "region";
    }

    private static ShapeClipboardAction ClipboardAction( string name ) => name switch
    {
        "capture_region_object" => ShapeClipboardAction.CaptureRegion,
        "insert_image_object" => ShapeClipboardAction.InsertImage,
        "paste_shapes" => ShapeClipboardAction.Paste,
        "paste_as_notes" => ShapeClipboardAction.PasteAsNotes,
        "cut_shapes" => ShapeClipboardAction.Cut,
        "copy_shapes_image" => ShapeClipboardAction.CopyAsImage,
        "copy_as_markdown" => ShapeClipboardAction.CopyAsMarkdown,
        _ => ShapeClipboardAction.Copy
    };

    private static string Metadata( CommandDef command )
    {
        var operation = command.Operation;
        var request = operation switch
        {
            ReviewCommand review => $"Review annotated={review.Annotated}",
            ImageImportCommand import => "Import " + import.Source,
            CaptureCommand { ProblemReport: true } => "Problem report",
            CaptureCommand capture => $"Capture {capture.Area} {capture.Sink}",
            ExportCommand export => $"Export annotated={export.Annotated} clipboard={export.Clipboard}",
            MarkdownCommand => "Markdown board",
            PdfCommand pdf => "Pdf scope=" + pdf.Scope,
            SvgCommand svg => "Svg whole board=" + svg.WholeBoard,
            ReplayCommand replay => "Replay " + replay.Format,
            PdfImportCommand => "Pdf import",
            ShapeClipboardCommand clipboard => "ShapeClipboard " + clipboard.Action,
            _ => "none"
        };

        var unbounded = operation is { Choosing: true } &&
                        OperationSpecs.For( operation.Slot ).UnboundedWhileChoosing;

        var selectionExempt = command.Name.Contains( "selection", StringComparison.Ordinal ) && operation is CaptureCommand;

        return Describe( request, operation?.NeedsFinishedCanvas == true, operation?.Gate ?? CaptureGate.None, unbounded, selectionExempt );
    }

    private static string Describe( string request, bool pixel, CaptureGate gate, bool unbounded, bool selectionExempt ) =>
        $"{request}; finished canvas={pixel}; gate={gate}; no deadline={unbounded}; selection exempt={selectionExempt}";
}
