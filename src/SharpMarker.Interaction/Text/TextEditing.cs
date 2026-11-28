using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextEditing
{
    private readonly InteractionRuntime _owner;

    internal TextEditing( InteractionRuntime owner ) => _owner = owner;

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    /// <summary>The text being typed, while its surface is on the stack; only <see cref="BeginText"/> and <see cref="FinishText"/> set it.</summary>
    internal TextSurface? Active { get; private set; }

    /// <summary>The value a page change would leave, including kept text, before it closes any editor or changes selection.</summary>
    internal Session PreparedSession( bool keepExistingText = false )
    {
        var text = Active;
        if ( text is null )
        {
            return State.Session;
        }

        var result = text.FinishResult( keepExistingText || !text.IsExisting );
        if ( result?.Success != true )
        {
            return State.Session;
        }

        var committed = HistoryEdits.Commit( State.Session, State.Scene.Id, result.Value, text.HistoryLabel, State.Kinds, cap: State.Config.Drawing.UndoLimit,
            at: State.Clock.UtcNow );

        return committed.Success ? committed.Value : State.Session;
    }

    internal Outcome BeginText( Point2 point, Shape? original = null )
    {
        if ( original is null && !_owner.Publisher.AdmitNewShapes( 1 ) )
        {
            return Outcome.Consumed;
        }

        if ( original is not null &&
             (original.Locked || original.Group is { } group && State.Scene.Shapes.Any( shape => shape.Group == group && shape.Locked )) )
        {
            _owner.Publisher.TellRefusal( EditRefusal.AllLocked );

            return Outcome.Consumed;
        }

        var result = FinishText( true, false );
        if ( original is null && !_owner.Publisher.AdmitNewShapes( 1 ) )
        {
            return result;
        }

        State.Surfaces.Remove( new( SurfaceNames.Properties ) );
        var note = original is null && State.StickyNoteArmed ? State.NextNoteColor : ( Rgba? ) null;
        Active = new( _owner.TextView, point, original, note );
        State.Surfaces.Push( Active );

        return result.Combine(
            Outcome.With( new EnableTextInput( State.Viewport.ToScreen( State.Kinds.WorldBounds( Active.Snapshot, State.ShapeContext ) ) ) ) );
    }

    internal Outcome FinishText( bool keep, bool exit )
    {
        var text = Active;
        Active = null;
        if ( text is null )
        {
            return Outcome.Ignored;
        }

        State.Surfaces.Remove( text.Id );
        var result = text.Finish( keep, out var published );
        if ( exit && !text.IsExisting && (published || !keep || text.IsEmpty) )
        {
            State.StickyNoteMode = false;
            _owner.Publisher.Publish( State.Session with { Tools = State.Session.Tools with { CurrentTool = Tool.Pen } } );
        }

        var canceled = State
            .Operations.Cancel( OperationSlot.TextPaste )
            .Concat( State.Operations.Cancel( OperationSlot.TextCopy ) );

        return result
            .Combine( Outcome.With( new EnableTextInput( null ) ) )
            .Combine( Outcome.With( [.. canceled.Select( operation => ( Effect ) new CancelOperation( operation ) )] ) );
    }
}
