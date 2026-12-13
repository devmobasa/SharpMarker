using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class TextContext : DocumentReadContext, ITextContext
{
    public UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal TextContext( InteractionRuntime owner ) : base( owner.State ) => _owner = owner;

    public Outcome FinishText( bool keep, bool exit ) => _owner.Text.FinishText( keep, exit );

    public Outcome BeginText( Point2 point ) => _owner.Text.BeginText( point );

    public Outcome Apply( EditResult<Scene> result, string label, out bool published, PublicationIntent intent ) =>
        _owner.Publisher.Apply( result, label, out published, intent: intent );

    public bool ValidProperty( string id, PropertyValue value, IEnumerable<Shape> shapes ) => _owner.Styles.ValidProperty( id, value, shapes );

    public float VisibleCanvasBottom => MathF.Max( 0, Viewport.Size.Height - (_owner.State.StatusBarShown ? 32 : 0) );

    public Outcome WriteText( string text, TextCopied completion )
    {
        var operation = _owner.State.Operations.Admit( OperationSlot.TextCopy, _owner.UiText.Operations );

        return operation.Accepted
            ? Outcome.With( new TextClipboardWrite( LocalNames.TextPlainCharsetUtf8, text, operation.Id, completion ) )
            : Outcome.Consumed;
    }

    public (Outcome Outcome, OperationId? Operation) ReadText( Guid generation, int revision )
    {
        var operation = _owner.State.Operations.Admit( OperationSlot.TextPaste, _owner.UiText.Operations );

        if ( !operation.Accepted )
        {
            return (Outcome.Consumed, null);
        }

        return (Outcome.With( new ReadTextClipboard( operation.Id, generation, revision ) ), operation.Id);
    }

    public void TellCheckboxLimit( ) => _owner.State.Notices.Tell( UiText.CommandPanel.Lists[TextListKey.TooLong] );

    public void GuardExit( ) => _owner.State.TextExitGuard = Clock.After( TimeSpan.FromMilliseconds( 800 ) );

    /// <summary>The text's preview shows only while no other owner holds the shared slot, as a drag with another button over it does.</summary>
    public void SetPreview( object owner, ScenePreview preview ) => _owner.State.PreviewSlot.Set( owner, preview );

    public void ReleasePreview( object owner ) => _owner.State.PreviewSlot.Release( owner );
}

file static class LocalNames
{
    internal const string TextPlainCharsetUtf8 = "text/plain;charset=utf-8";
}
