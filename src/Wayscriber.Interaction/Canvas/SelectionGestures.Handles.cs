using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;
using DomainTokens = global::Wayscriber.Domain;
using DrawingHandleNames = Wayscriber.Interaction.Names.DrawingHandleNames;

namespace Wayscriber.Interaction.Canvas;

internal sealed partial class SelectionGestures
{
    private Scene? _handlesScene;

    private ImmutableArray<ShapeId> _handlesSelection;

    private Viewport? _handlesViewport;

    private IReadOnlyList<SelectionHandle> _handles = [];

    private IReadOnlyList<SelectionHandle> _baseHandles = [];

    private Viewport? _handlesBasis;

    private SelectionFrame? _selectionFrame;

    /// <summary>A frame for each selected object, when several are selected.</summary>
    private ImmutableArray<SelectionFrame> _objectFrames = [];

    private ShapePreviewVisual? _handlesPreview;

    private IReadOnlyList<SelectionHandle>? _styledHandles;

    private static WidgetKind HandleKind( string id ) => id == LocalNames.Rotate ? WidgetKind.RotateHandle :
        id.StartsWith( DomainTokens.ProtocolNames.Vertex, StringComparison.Ordinal ) ? WidgetKind.VertexHandle : WidgetKind.Handle;

    /// <summary>The handles and the preview the frame and handle nodes were made for, which steady frames draw again as they are.</summary>
    private (IReadOnlyList<SelectionHandle> Handles, ShapePreviewVisual? Preview)? _builtFor;

    private readonly List<DisplayNode> _built = [];

    /// <summary>
    /// Adds the selection frame and one node per handle, following the current preview. The settled handles are the same list from frame
    /// to frame, so their nodes are made again only when the handles or the preview change.
    /// </summary>
    internal void Build( DisplayListBuilder builder, ShapePreviewVisual? preview )
    {
        var handles = Handles( preview );
        if ( _builtFor is not { } built || !ReferenceEquals( built.Handles, handles ) || !ReferenceEquals( built.Preview, preview ) )
        {
            _builtFor = (handles, preview);
            _built.Clear( );
            BuildFrame( handles, preview );
            BuildHandles( handles );
        }

        foreach ( var node in _built )
        {
            builder.Add( node );
        }
    }

    private void BuildHandles( IReadOnlyList<SelectionHandle> handles )
    {
        foreach ( var handle in handles )
        {
            var bounds = Rect2
                .FromPoints( handle.ScreenPoint, handle.ScreenPoint )
                .Inflate( handle.Id.Value == DomainTokens.DrawingHandleNames.Bend ? 5 : 4 );

            _built.Add( new( new( NodeLayer.Live, LocalNames.Selection + handle.Id.Value, 0 ), bounds, NodeSpace.Screen,
                new WidgetVisual( HandleKind( handle.Id.Value ), handle.Id.Value ) ) );
        }
    }

    /// <summary>The selection's handles in screen space. Settled handles are cached per scene, selection and view.</summary>
    internal IReadOnlyList<SelectionHandle> Handles( ShapePreviewVisual? preview )
    {
        if ( State.Cropping )
        {
            return [];
        }

        if ( !ReferenceEquals( _handlesScene, State.Scene ) || _handlesSelection != State.Selection )
        {
            _handlesScene = State.Scene;
            _handlesSelection = State.Selection;
            _handlesBasis = State.Viewport;
            _handlesViewport = State.Viewport;
            _handles = SelectionHandles.For( State, resolvePreview: false );
            _baseHandles = _handles;
            var selected = State
                .Selection.Select( id => State.Index.TryGet( id, out var shape ) ? shape : null )
                .OfType<Shape>( )
                .ToArray( );

            _selectionFrame = SelectionFrame.For( selected, State.Kinds, State.ShapeContext );
            _objectFrames = SelectionFrame.ForObjects( selected, State.Kinds, State.ShapeContext );
            _handlesPreview = null;
        }
        else if ( _handlesViewport != State.Viewport )
        {
            _handlesViewport = State.Viewport;
            _handlesPreview = null;
            _handles = _baseHandles
                .Select( handle => handle with { ScreenPoint = State.Viewport.ToScreen( _handlesBasis!.ToScene( handle.ScreenPoint ) ) } )
                .ToArray( );
        }

        if ( State.Selection.Length == 1 && State.HasPreview && preview is not RotateVisual )
        {
            return SelectionHandles.For( State );
        }

        if ( preview is RotateVisual { SelectionBounds: { } mixedBounds } )
        {
            return SelectionHandles.ForBounds( mixedBounds, State.Viewport, rotate: true );
        }

        if ( preview is RotateVisual rotation )
        {
            var transform = Affine2.Rotation( rotation.Radians, rotation.Pivot );

            return _baseHandles
                .Select( handle => handle with
                {
                    ScreenPoint = State.Viewport.ToScreen( transform.Transform( _handlesBasis!.ToScene( handle.ScreenPoint ) ) )
                } )
                .ToArray( );
        }

        if ( preview is StyleVisual
            {
                Property.Value: DomainTokens.DrawingPropertyNames.Rotation
                 or DomainTokens.DrawingPropertyNames.Sides
                 or DomainTokens.DrawingPropertyNames.ArrowStyle
                 or DomainTokens.DrawingPropertyNames.Heads
                 or DomainTokens.DrawingPropertyNames.Bend
                 or DomainTokens.DrawingPropertyNames.HeadLength
                 or DomainTokens.DrawingPropertyNames.HeadAngle
                 or DomainTokens.DrawingPropertyNames.Label
            } &&
             State.Selection.Length > 1 )
        {
            // A per-object angle edit has no shared moving frame. Rebuild its settled handles once at commit.
            return [];
        }

        if ( preview is StyleVisual
            {
                Property.Value: DomainTokens.DrawingPropertyNames.FontSize
                or DomainTokens.DrawingPropertyNames.Radius
                or DomainTokens.DrawingPropertyNames.HeadLength
                or DomainTokens.DrawingPropertyNames.HeadAngle
                or DomainTokens.DrawingPropertyNames.Rotation
                or DomainTokens.DrawingPropertyNames.ArrowStyle
                or DomainTokens.DrawingPropertyNames.Heads
                or DomainTokens.DrawingPropertyNames.Bend
                or DomainTokens.DrawingPropertyNames.Label
            } )
        {
            if ( _handlesPreview != preview )
            {
                _handlesPreview = preview;
                _styledHandles = SelectionHandles.For( State );
            }

            return _styledHandles!;
        }

        _handlesPreview = null;
        var bounds = preview switch
        {
            MoveVisual move => move.SelectionBounds,
            ResizeVisual resize => resize.TargetBounds,
            _ => null
        };

        return bounds is { } box && State.Selection.Length > 1
            ? SelectionHandles.ForBounds( box, State.Viewport, (preview as ResizeVisual)?.FrameToWorld )
            : _handles;
    }

    private void BuildFrame( IReadOnlyList<SelectionHandle> handles, ShapePreviewVisual? preview )
    {
        var frame = _selectionFrame;
        if ( frame is null || handles.Count == 0 || State.Cropping )
        {
            return;
        }

        var bounds = frame.Bounds;
        var transform = frame.ToWorld;
        if ( preview is RotateVisual { SelectionBounds: { } mixedBounds } )
        {
            bounds = mixedBounds;
            transform = Affine2.Identity;
        }
        else if ( preview is MoveVisual { SelectionBounds: { } movedBounds } && State.Selection.Length > 1 )
        {
            bounds = movedBounds;
            transform = Affine2.Identity;
        }
        else if ( preview is RotateVisual rotation )
        {
            transform = transform.Then( Affine2.Rotation( rotation.Radians, rotation.Pivot ) );
        }
        else if ( preview is MoveVisual move )
        {
            transform = transform.Then( Affine2.Translation( move.Offset ) );
        }
        else if ( State.Selection.Length == 1 && State is { HasPreview: true, PrimaryShape: { } original } )
        {
            var shape = State.ResolveShape( original ) ?? original;
            bounds = State
                .Kinds.For( shape )
                .LocalBounds( shape, State.ShapeContext );

            transform = shape.Placement.Transform( bounds );
        }
        else if ( preview is ResizeVisual { Mode: ResizeMode.Group } resize )
        {
            bounds = resize.TargetBounds;
            transform = resize.FrameToWorld;
        }

        Point2 Screen( float x, float y ) => State.Viewport.ToScreen( transform.Transform( new Point2( x, y ) ) );

        var topLeft = Screen( bounds.Left, bounds.Top );
        var topRight = Screen( bounds.Right, bounds.Top );
        var bottomRight = Screen( bounds.Right, bounds.Bottom );
        var bottomLeft = Screen( bounds.Left, bounds.Bottom );
        var handle = RotateHandle( handles );

        var damage = Rect2
            .FromPoints( topLeft, topRight )
            .Union( Rect2.FromPoints( bottomRight, bottomLeft ) );

        if ( handle is { } point )
        {
            damage = damage.Union( Rect2
                .FromPoints( point, point )
                .Inflate( 4 ) );
        }

        // The boxes lie around the ink, so they reach a little past the frame around the whole selection.
        var objects = ObjectOutlines( preview );
        foreach ( var outline in objects )
        {
            damage = damage
                .Union( Rect2.FromPoints( outline.TopLeft, outline.BottomRight ) )
                .Union( Rect2.FromPoints( outline.TopRight, outline.BottomLeft ) );
        }

        _built.Add( new( new( NodeLayer.Live, LocalNames.SelectionFrame, 0 ), damage.Inflate( 2 ), NodeSpace.Screen,
            new SelectionFrameVisual( topLeft, topRight, bottomRight, bottomLeft, handle ) { Objects = objects } ) );
    }

    /// <summary>The object frames in screen space. Drags and geometry-changing previews show the shared frame alone until they end.</summary>
    private ImmutableArray<SelectionOutline> ObjectOutlines( ShapePreviewVisual? preview )
    {
        if ( ShouldHideOutlines( preview ) || _objectFrames.IsEmpty )
        {
            return [];
        }

        var outlines = ImmutableArray.CreateBuilder<SelectionOutline>( _objectFrames.Length );
        foreach ( var frame in _objectFrames )
        {
            var toPage = frame.ToWorld;
            var bounds = frame.Bounds;
            outlines.Add( new(
                State.Viewport.ToScreen( toPage.Transform( new Point2( bounds.Left, bounds.Top ) ) ),
                State.Viewport.ToScreen( toPage.Transform( new Point2( bounds.Right, bounds.Top ) ) ),
                State.Viewport.ToScreen( toPage.Transform( new Point2( bounds.Right, bounds.Bottom ) ) ),
                State.Viewport.ToScreen( toPage.Transform( new Point2( bounds.Left, bounds.Bottom ) ) ) ) );
        }

        return outlines.MoveToImmutable( );
    }

    private static bool ShouldHideOutlines( ShapePreviewVisual? preview ) => preview is not null && preview is not StyleVisual
    {
        Property.Value: DomainTokens.DrawingPropertyNames.Stroke
            or DomainTokens.DrawingPropertyNames.Fill
            or DomainTokens.DrawingPropertyNames.Opacity
            or DomainTokens.DrawingPropertyNames.Background
            or DomainTokens.DrawingPropertyNames.TextHalo
    };

    private static Point2? RotateHandle( IReadOnlyList<SelectionHandle> handles )
    {
        foreach ( var handle in handles )
        {
            if ( handle.Id.Value == DrawingHandleNames.Rotate )
            {
                return handle.ScreenPoint;
            }
        }

        return null;
    }
}

file static class LocalNames
{
    internal const string Rotate = "rotate";

    internal const string Selection = "selection:";

    internal const string SelectionFrame = "selection-frame";
}
