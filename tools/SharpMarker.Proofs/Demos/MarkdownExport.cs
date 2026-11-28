using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>A real two-page Markdown export, made offline through the production folder writer and PDF picture renderer.</summary>
internal static class MarkdownExport
{
    private const string ProofName = "markdown-export";

    private const string BoardName = "Markdown 示例 & notes";

    private const int PageWidth = 800;

    private const int PageHeight = 500;

    internal static readonly Proof Proof = new( ProofGroups.Demo, ProofName,
        "Save a two-page board with Chinese text, an attached callout and a redaction as Markdown; no compositor.", [], [], [], Run );

    private static Task<JsonObject> Run( ProofOptions options, CancellationToken stop )
    {
        var session = Sample( );
        var pages = session.Document.Scenes;
        using var text = new SkiaTextLayoutEngine( );
        var context = new ShapeContext( text, _ => null );
        var bodies = pages.Select( page => PageMarkdown.Format( page, KindCatalog.Create( ), context, includeHeading: false ).Text );
        var pictures = pages.Select( page => new PdfScene( page.Id, new( new( PageWidth, PageHeight ) ) ) );
        var request = new SaveBoardMarkdown( default, session, [.. pictures], [.. bodies], BoardName )
        {
            PageLabelFormat = UiText.SimplifiedChinese.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel]
        };
        var capture = new CaptureConfig { ScreenshotDirectory = options.Output, PdfFilenameTemplate = "{board}" };
        var result = new MarkdownExportService( ).Save( request, capture, new( ), 1, _ => null, DateTimeOffset.Now, stop );
        var path = result switch
        {
            CaptureFileResult.Published confirmed => confirmed.Path,
            CaptureFileResult.PublishedUnconfirmed warning => throw new ProofFailure( warning.Warning.Diagnostic ),
            CaptureFileResult.NotPublished failed => throw new ProofFailure( failed.Failure.Diagnostic ),
            null => throw new ProofFailure( "The Markdown export did not produce a file" )
        };

        var folder = Path.GetDirectoryName( path )!;
        Proof.Require( Directory.GetFiles( folder ).Length == pages.Length + 1, "The export must hold the Markdown and every page picture" );
        Console.WriteLine( path );

        return Task.FromResult( new JsonObject
        {
            [ToolingTokens.ProtocolNames.OwnedCompositor] = false,
            [ToolingTokens.ProtocolNames.PhysicalDesktop] = false,
            [LocalNames.Folder] = folder
        } );
    }

    private static Session Sample( )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var board = session.Document.ActiveBoard with { Name = BoardName };
        var boards = session.Document.Boards.Replace( session.Document.ActiveBoard, board );
        session = session with { Document = session.Document with { Boards = boards } };
        var first = session.Document.Active with
        {
            Name = "计划 / Planning",
            Shapes = [Text( session, "项目计划 / Project plan", new( 60, 60 ) ), Text( session, "中文文本与 English notes\n两页画板导出示例", new( 60, 130 ) )]
        };

        var note = Text( session, "检查导出的 Markdown\nCheck the relative image links", new( 180, 130 ) ) with
        {
            WrapWidth = 460,
            TextStyle = new( "Sans", 22, Background: global::SharpMarker.Domain.Kinds.StickyNotes.DefaultColor )
        };

        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 90, 150 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Callout ),
            Number = 1
        };

        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = callout.Placement,
            Style = session.Tools.StyleFor( Tool.Arrow ),
            End = new( 90, 0 ),
            StartAttachment = callout.Id,
            EndAttachment = note.Id
        };

        var source = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 80, 330 ), 0 ),
            Size = new( 580, 80 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Fill = new( 205, 55, 80 ) }
        };

        var redaction = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 250, 330 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 230, 80 ) ),
            Style = session.Tools.StyleFor( Tool.Redaction ),
            Mode = RedactionMode.BlackOut
        };

        var second = Scene.Create( "检查 / Review" ) with
        {
            Board = first.Board,
            Shapes = [Text( session, "检查 / Review", new( 60, 60 ) ), callout, note, arrow, source, redaction]
        };

        return session with
        {
            Document = session.Document with { Scenes = [first, second] },
            Histories = session.Histories.Add( second.Id, SceneHistory.Empty )
        };
    }

    private static TextShape Text( Session session, string text, Point2 at ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = session.Tools.StyleFor( Tool.Text ),
        Text = text,
        TextStyle = new( "Sans", 24 )
    };
}

file static class LocalNames
{
    internal const string Folder = "folder";
}
