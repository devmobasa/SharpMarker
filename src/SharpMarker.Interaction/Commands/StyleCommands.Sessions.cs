using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    /// <summary>The style edit under way; it lets go of itself as it commits or cancels, so a finished edit is never held here.</summary>
    internal StyleEditSession? Active { get; private set; }

    internal StyleEditSession? BeginStyleEdit( StyleTarget? target = null, string? property = null )
    {
        var presentation = target ?? _owner.StyleView.PresentationTargetFor( property );
        _owner.StyleView.PrepareStyleEdit( presentation );
        Active?.Cancel( );
        var chosen = presentation ??
                     (_owner.Text.Active is not null ? StyleTarget.TypedText : State.Selection.IsEmpty ? StyleTarget.Defaults : StyleTarget.Selection);

        if ( chosen == StyleTarget.Defaults && State.Session.Tools.CurrentTool == Tool.Select || chosen == StyleTarget.TypedText && _owner.Text.Active is null )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.SelectADrawingFirst );

            return null;
        }

        if ( chosen == StyleTarget.Selection )
        {
            var editable = State.Scene.Shapes.Any( shape =>
                State.Selection.Contains( shape.Id ) &&
                !shape.Locked &&
                (shape.Group is null || !State.Scene.Shapes.Any( other => other.Group == shape.Group && other.Locked )) );

            if ( !editable )
            {
                _owner.Publisher.TellRefusal( State.Selection.IsEmpty ? EditRefusal.NoSelection : EditRefusal.AllLocked );

                return null;
            }
        }

        Active = new( _owner.StyleView, chosen, _owner.Text.Active, Ended );

        return Active;
    }

    private void Ended( StyleEditSession edit )
    {
        if ( ReferenceEquals( Active, edit ) )
        {
            Active = null;
        }
    }
}
