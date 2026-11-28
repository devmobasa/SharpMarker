using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed class DrawStampSession : SceneGesture<IDrawStampContext>
{
    public override PublicationIntent Intent => PublicationIntent.AdmittedContent;

    private const float DragThreshold = 3;

    private readonly Point2 _centre;

    private readonly ShapeId _id = ShapeId.New( );

    private readonly Style _style;

    private readonly StampGlyph _glyph;

    private float _size;

    private Point2? _pointer;

    internal DrawStampSession( IDrawStampContext app, Point2 centre, Style style ) : base( app )
    {
        _centre = centre;
        _style = style;
        _glyph = app.Session.Tools.StampGlyph;
        _size = app.Session.Tools.StampSize;
        State.TakePreview( this, new( Before, shape => shape, Draft ) );
    }

    public override string Label => ToolCaptions.HistoryName( Tool.Stamp );

    private Shape Draft( ) => new StampShape { Id = _id, Placement = new( _centre, 0 ), Style = _style, Glyph = _glyph, Size = _size };

    public override Outcome Update( InputEvent input )
    {
        if ( Position( input ) is { } point )
        {
            var delta = State.Viewport.ToScene( point ) - _centre;
            var radius = MathF.Max( MathF.Abs( delta.X ), MathF.Abs( delta.Y ) );
            if ( radius * State.Viewport.Zoom >= DragThreshold )
            {
                _size = Math.Clamp( radius * 2, StampLimits.MinimumSize, StampLimits.MaximumSize );
                _pointer = point;
            }
        }

        return Outcome.Consumed;
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _pointer is { } pointer && ShapeSizeBadge.IsEnabled( State ) )
        {
            var text = ShapeSizeBadge.BoxText( new( 0, 0, _size, _size ), App.UiText.Paint );
            ShapeSizeBadge.Add( builder, text, pointer, layout.Viewport );
        }
    }

    public override EditResult<Scene>? Commit( ) => SceneEdits.Add( Before, [Draft( )] );
}
