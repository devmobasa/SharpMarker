using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Temporarily displays a drawing session with its own pages, tools and history.</summary>
internal sealed class TourPracticeBoard( InteractionRuntime owner )
{
    private const float SampleLeftFraction = 0.18f;

    private const float SampleTopFraction = 0.36f;

    private const float SampleFontSize = 28;

    private OriginalDrawing? _original;

    internal Session? DocumentForSave => _original?.Session;

    internal Outcome Settle( bool wanted, bool canOpen )
    {
        if ( _original is not null )
        {
            return wanted ? Outcome.Ignored : Restore( );
        }

        return wanted && canOpen && !HasPendingDrawingEdit( ) ? Open( ) : Outcome.Ignored;
    }

    // Paste has no progress card, and hiding can remove a progress card before its operation finishes. A redaction that waits for its
    // pixels is not on the page yet, and it could not be added to a drawing that is set aside.
    private bool HasPendingDrawingEdit( ) => owner.State.Operations.IsBusy( OperationSlot.SessionFile ) ||
        owner.State.Operations.IsBusy( OperationSlot.Import ) || owner.State.Operations.IsBusy( OperationSlot.PdfImport ) ||
        owner.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) || owner.State.Operations.IsBusy( OperationSlot.RedactionFreeze );

    private Outcome Open( )
    {
        var state = owner.State;
        var before = owner.Scenes.FinishForSceneChange( );
        var original = owner.PersistenceSnapshot;
        var previousBoard = state.PreviousBoard;

        var viewport = state.Viewport.Reset( ) with { Offset = default };
        var practice = Create( original.Tools, viewport );
        if ( !owner.Publisher.PublishPractice( practice ) )
        {
            return before;
        }

        // The practice board starts with the preset's tools, so the preset stays chosen on it.
        Remember( new( original, previousBoard, state.PenBeforeBoards, state.StyleLibrary.ChosenPreset, state.StyleLibrary.BeforePreset,
            state.StickyNoteMode, state.NextNoteColor, state.EraserMode ) );
        state.PreviousBoard = null;
        state.PenBeforeBoards = null;
        state.Viewport = viewport;

        return before.Combine( owner.Scenes.RefreshForScene( ) );
    }

    internal Outcome Restore( )
    {
        if ( _original is not { } previous )
        {
            return Outcome.Ignored;
        }

        var state = owner.State;
        var before = owner.Scenes.FinishForSceneChange( );
        if ( !owner.Publisher.PublishPractice( previous.Session ) )
        {
            return before;
        }

        Remember( null );
        state.PreviousBoard = previous.PreviousBoard;
        state.PenBeforeBoards = previous.PenBeforeBoards;
        state.StickyNoteMode = previous.StickyNoteMode;
        state.NextNoteColor = previous.NextNoteColor;
        state.EraserMode = previous.EraserMode;
        state.StyleLibrary.GiveBackPreset( previous.ChosenPreset, previous.BeforePreset );
        state.Viewport = state.Viewport.Reset( );

        return before.Combine( owner.Scenes.RefreshForScene( ) );
    }

    /// <summary>
    /// Gives the drawing that is set aside the settings a reload changed; its document and the user's own choices stay. The tools from before
    /// a chosen preset stay too, as they do in a reload without the practice board.
    /// </summary>
    internal void ReloadDrawingSettings( DrawingConfig previous, DrawingConfig drawing )
    {
        if ( _original is not { } original )
        {
            return;
        }

        var tools = SessionDefaults.ReloadDrawingTools( original.Session.Tools, previous, drawing );
        if ( tools != original.Session.Tools )
        {
            Remember( original with { Session = original.Session with { Tools = tools } } );
        }
    }

    private void Remember( OriginalDrawing? original ) => _original = original;

    private sealed record OriginalDrawing(
        Session Session, BoardId? PreviousBoard, Rgba? PenBeforeBoards, Guid? ChosenPreset, ToolSettings? BeforePreset,
        bool StickyNoteMode, Rgba NextNoteColor, EraserMode EraserMode );

    private Session Create( ToolSettings tools, Viewport viewport )
    {
        var text = owner.UiText.Tour;
        var session = Session.Create( text.PracticeBoard, start: BoardId.Whiteboard );
        var page = session.Document.Active;
        var board = session.Document.ActiveBoard with { Name = text.PracticeBoard, Persist = false };
        var sample = Sample( viewport, session.Tools.StyleFor( Tool.Text ), text.PracticeSample );
        var document = session.Document with
        {
            Boards = session.Document.Boards.Replace( session.Document.ActiveBoard, board ),
            Scenes = session.Document.Scenes.Replace( page, page with { Shapes = [sample] } )
        };

        return session with { Document = document, Tools = tools with { CurrentTool = Tool.Pen } };
    }

    private static TextShape Sample( Viewport viewport, Style style, string example )
    {
        var location = new Point2( viewport.Size.Width * SampleLeftFraction, viewport.Size.Height * SampleTopFraction );

        return new( )
        {
            Id = ShapeId.New( ),
            Placement = new( viewport.ToScene( location ), 0 ),
            Style = style with { Stroke = DrawingColors.Named( TokenNames.Black ) },
            Text = example,
            TextStyle = new( FontNames.Sans, SampleFontSize )
        };
    }
}
