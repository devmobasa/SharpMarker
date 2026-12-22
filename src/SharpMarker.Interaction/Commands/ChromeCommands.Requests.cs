using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    private Effect Request( OperationCommand operation, OperationId id, string pageLabelFormat, string hiddenText ) => operation switch
    {
        ReviewCommand review => new StartReviewPreparation( id, State.Session, review.Annotated ),
        CaptureCommand capture => new CaptureScreen( id, capture.Area, capture.Sink ) { ProblemReport = capture.ProblemReport },
        ExportCommand export => new ExportCanvas( id, State.Session, State.Scene.Id, export.Annotated, export.Clipboard, export.AlsoSave ),
        MarkdownCommand => MarkdownRequest( id, pageLabelFormat, hiddenText ),
        PdfCommand pdf => PdfRequest( id, pdf.Scope ),
        SvgCommand svg => SvgRequest( id, svg.WholeBoard ),
        ReplayCommand replay => ReplayRequest( id, replay.Format ),
        ImageImportCommand { Source: ImageImportSource.Clipboard } => new ClipboardRead( id, [ProtocolNames.ImagePng] ),
        ImageImportCommand { Source: ImageImportSource.RetrySceneImage } => new LoadImage( id, State.Scene.Id ),
        ImageImportCommand { Source: ImageImportSource.RetryObjectImage } => new LoadImage( id, State.Scene.Id, PrimaryImageAsset( ) ),
        ImageImportCommand => new OpenFileDialog( id ),
        RecordingStartCommand => new StartScreenRecording( id, State.Config.Capture.RememberRecordingScreen ),
        RecordingFinishCommand finish => new FinishScreenRecording( id, finish.Recover ),
        PdfImportCommand => new ImportPdfFile( id, DocumentEdits.SceneLimit - (State.Session.Document.Scenes.Length - 1),
            ImageSceneEdits.AvailableBytes( State.Session, State.Kinds ) ),
        _ => throw new ArgumentOutOfRangeException( nameof( operation ), operation, null )
    };

    /// <summary>All board pages, including empty ones, with the exact text context and placeholders used by Copy as Markdown.</summary>
    private SaveBoardMarkdown MarkdownRequest( OperationId id, string pageLabelFormat, string hiddenText )
    {
        var document = State.Session.Document;
        var pages = document
            .PagesOf( State.Scene.Board )
            .ToArray( );

        var text = pages.Select( page => FormatPage( page, hiddenText ) );

        return new( id, State.Session, [.. pages.Select( PdfPage )], [.. text], document.ActiveBoard.Name )
        {
            PageLabelFormat = pageLabelFormat
        };
    }

    private string FormatPage( Scene page, string hiddenText ) =>
        PageMarkdown.Format( page, State.Kinds, State.ShapeContext, includeHeading: false, hiddenText: hiddenText ).Text;

    /// <summary>
    /// A PDF of the page shown; of its board's pages; or of every board's, board by board. A PDF of several pages leaves out blank ones, such as
    /// the live desktop's usually empty page. It is titled "Whiteboard - Page 2", "Whiteboard" or after the session.
    /// </summary>
    private SavePdf PdfRequest( OperationId id, PdfScope scope )
    {
        var document = State.Session.Document;
        var board = document.ActiveBoard.Name;
        var pages = scope switch
        {
            PdfScope.Page => [State.Scene],
            PdfScope.Board => document
                .PagesOf( State.Scene.Board )
                .Where( page => !document.IsBlank( page ) ),
            _ => document
                .PagesByBoard( )
                .Where( page => !document.IsBlank( page ) )
        };

        var name = scope switch
        {
            PdfScope.Page => board + " - " + State.Scene.Name,
            PdfScope.Board => board,
            _ => State.Session.Info.Name
        };

        return new( id, State.Session, [.. pages.Select( PdfPage )], name, scope == PdfScope.All ? "all boards" : board,
            scope == PdfScope.Page ? State.Scene.Name : ExportNames.AllPages );
    }

    /// <summary>The page's drawing history as frames for a file, in the view a PDF of the page has.</summary>
    private SaveReplay ReplayRequest( OperationId id, ReplayFormat format )
    {
        var player = _owner.Playback.Replay!;
        var frames = player.Kept
            .Select( index => player.Timeline.Shown[index] )
            .ToImmutableArray( );

        var board = State.Session.Document.ActiveBoard.Name;
        var view = PdfPage( State.Scene ).View;
        var wholeBoard = player.Scope == ReplayScope.Board;
        var name = wholeBoard ? board : board + " - " + State.Scene.Name;
        var page = wholeBoard ? ExportNames.AllPages : State.Scene.Name;
        var steps = player.Paces.Select( pace => Math.Max( 1, ( int ) Math.Round( pace.TotalMilliseconds ) ) );
        var drawing = State.Config.Drawing;
        var options = new ReplayFileOptions( drawing.ReplayHoldFirstSeconds, drawing.ReplayHoldLastSeconds, drawing.ReplaySize, drawing.ReplayLivePage,
            drawing.ReplayAnimateStrokes, drawing.ReplayPageTransition );
        var request = new SaveReplay( id, State.Session, State.Scene.Id, frames, view, format, [.. steps], options, name, board, page )
        {
            Jumps = Jumps( player.Kept ),
            PageViews = PageViews( frames ),
            Copy = player.CopyOnSave
        };

        _owner.Playback.Stop( tell: false );

        return request;
    }

    /// <summary>Each page's own view: a board's pages can each have been moved somewhere else.</summary>
    private ImmutableDictionary<SceneId, Viewport> PageViews( ImmutableArray<Scene> frames ) => frames
        .DistinctBy( frame => frame.Id )
        .ToImmutableDictionary( frame => frame.Id, frame => PdfPage( frame ).View );

    /// <summary>Where the kept frames skip some, as places among them.</summary>
    private static ImmutableArray<int> Jumps( ImmutableArray<int> kept ) =>
        [.. Enumerable.Range( 0, kept.Length - 1 ).Where( index => kept[index + 1] != kept[index] + 1 )];

    /// <summary>The page shown, or its board's pages with something on them, an SVG file each, named as the PDF of the same pages is.</summary>
    private SaveSvg SvgRequest( OperationId id, bool wholeBoard )
    {
        var document = State.Session.Document;
        var board = document.ActiveBoard.Name;
        if ( !wholeBoard )
        {
            return new( id, State.Session, [PdfPage( State.Scene )], board + " - " + State.Scene.Name, board, NumberFiles: false );
        }

        var pages = document
            .PagesOf( State.Scene.Board )
            .Where( page => !document.IsBlank( page ) );

        return new( id, State.Session, [.. pages.Select( PdfPage )], board, board, NumberFiles: true );
    }

    /// <summary>A scene as a PDF page: at the screen's size, and a board where it has been moved to.</summary>
    private PdfScene PdfPage( Scene scene ) => new( scene.Id, new Viewport( State.Viewport.Size ) { Offset = _owner.Scenes.OffsetOf( scene ) } );

    private AssetId PrimaryImageAsset( )
    {
        var shape = State.Scene.Shapes.First( shape => shape.Id == State.Primary );

        return State
            .Kinds.For( shape )
            .Inspect( shape, State.Session.Document.Assets )
            .Assets.Single( );
    }
}
