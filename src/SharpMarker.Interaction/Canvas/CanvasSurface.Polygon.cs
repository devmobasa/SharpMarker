using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Canvas;

internal sealed partial class CanvasSurface
{
    private FreeformPolygonDraft? _polygonDraft;

    internal void CancelPolygonDraft( )
    {
        if ( _polygonDraft is not null && State.NoticeKind == NoticeKind.PolygonDraft )
        {
            State.Tell( "" );
        }

        _polygonDraft = null;
    }

    /// <summary>
    /// A draft whose page changed under it, as when a blur that waited for its pixels arrives, or whose tool went, is no longer drawn and
    /// could only be refused: it ends, rather than taking presses and holding the canvas unseen.
    /// </summary>
    internal void CancelStalePolygonDraft( )
    {
        if ( _polygonDraft is { Stale: true } )
        {
            CancelPolygonDraft( );
        }
    }

    private Outcome? PolygonPress( SharpMarker.Interaction.Input.PointerButton input )
    {
        if ( _polygonDraft is not null )
        {
            return _polygonDraft.Click( input ) ? FinishPolygonDraft( input.Timestamp ) : Outcome.Consumed;
        }

        if ( input.Button != MouseButton.Left || PressTool != SharpMarker.Domain.Tool.Polygon ||
             State.Session.Tools.Polygon.Kind != SharpMarker.Domain.PolygonGeneratorKind.Freeform )
        {
            return null;
        }

        _polygonDraft = new( _app, State.Viewport.ToScene( input.Position ) );
        _polygonDraft.FirstClick( input );
        State.Tell( _app.UiText.Canvas.PolygonHint, NoticeKind.PolygonDraft );

        return Outcome.Consumed;
    }

    private Outcome FinishPolygonDraft( long timestamp )
    {
        var before = State.Scene;
        var result = _polygonDraft!.Finish( );
        if ( !ReferenceEquals( State.Scene, before ) )
        {
            // A polygon finished is a stroke ended, which the toolbar's idle fade waits four seconds after.
            Drew( timestamp, SharpMarker.Domain.Tool.Polygon );
            CancelPolygonDraft( );
        }

        return result;
    }
}
