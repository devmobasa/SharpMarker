using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    /// <summary>
    /// Fill on or off, from the toolbar's checkbox or <c>toggle_fill</c>: for the shape being typed, else the selection, else the next shapes of
    /// the current tool, as one style edit, also while Spotlight is on. Turning it on brings back the last fill colour, or the stroke's. It waits
    /// for a gesture under way, whose commit would undo it. The shape the checkbox shows decides the direction, so a click always flips what
    /// it shows. A command run where nothing can be filled says so, and one that changed the drawing says what it did unless the edit gave a
    /// notice of its own, such as skipped locked objects, even one worded as the last; the checkbox shows its own state.
    /// </summary>
    internal Outcome ToggleFill( bool announce )
    {
        if ( _owner.Canvas.HasGesture )
        {
            State.Notices.Tell( _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        var shape = _owner.FillShape( );
        var fills = shape is not null ? _owner.HasFill( shape ) : ToolbarStyles.Fills( State.Session.Tools.CurrentTool );
        if ( !fills )
        {
            return Refuse( announce );
        }

        var target = _owner.Text.Active is not null ? StyleTarget.TypedText : State.Selection.IsEmpty ? StyleTarget.Defaults : StyleTarget.Selection;
        var edit = _owner.Styles.BeginStyleEdit( target );
        if ( edit is null )
        {
            return Outcome.Consumed;
        }

        var style = shape?.Style ?? State.Session.Tools.StyleFor( State.Session.Tools.CurrentTool );
        var filled = style.Fill is null;
        if ( !edit.Preview( WidgetIds.Fill, new PropertyValue.Color( filled ? State.Session.Tools.LastFill ?? style.Stroke : null ) ) )
        {
            edit.Cancel( );

            return Refuse( announce );
        }

        var session = State.Session;
        var notices = State.Notices.Revision;
        var outcome = edit.Commit( );
        if ( announce && !ReferenceEquals( session, State.Session ) && State.Notices.Revision == notices )
        {
            State.Notices.Tell( filled ? _owner.UiText.StyleNotices.FillOn : _owner.UiText.StyleNotices.FillOff );
        }

        return outcome;
    }

    private Outcome Refuse( bool announce )
    {
        if ( announce )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.FillDoesNotApply );
        }

        return Outcome.Consumed;
    }
}
