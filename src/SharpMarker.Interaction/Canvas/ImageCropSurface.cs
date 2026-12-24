using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>Only this image's pixel crop and eight grips are mutable; the document publishes once on Enter.</summary>
internal sealed class ImageCropSurface : ISurface
{
    private readonly IImageCropContext _app;

    private readonly ImageShape _original;

    private readonly AssetInfo _metadata;

    private readonly Rect2 _source;

    private readonly Affine2 _inverse;

    private PixelCrop _crop;

    private (Point2 Point, PixelCrop Crop, CropHandle Handle)? _drag;

    internal ImageCropSurface( IImageCropContext app, ImageShape image, AssetInfo metadata )
    {
        _app = app;
        _original = image;
        _metadata = metadata;
        _source = image.Crop ?? new( 0, 0, metadata.Width, metadata.Height );
        _crop = new( ( int ) _source.Left, ( int ) _source.Top, ( int ) _source.Right, ( int ) _source.Bottom );
        image
            .Placement.Transform( new( 0, 0, image.Size.Width, image.Size.Height ) )
            .TryInverse( out _inverse );

        app.Preview( this, image.Id, ( ) => Snapshot );
    }

    internal ImageShape Snapshot => _crop.Left == _source.Left && _crop.Top == _source.Top && _crop.Right == _source.Right && _crop.Bottom == _source.Bottom
        ? _original
        : ImageGeometry.Crop( _original, new( _crop.Left, _crop.Top, _crop.Right, _crop.Bottom ), _metadata );

    public SurfaceId Id { get; } = new( LocalNames.ImageCrop );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

    public int StackOrder => 23;

    public bool WantsKeys => true;

    public bool Contains( Point2 point ) => _app
        .Viewport.ToScreen( _app.Kinds.WorldBounds( Snapshot, _app.ShapeContext ) )
        .Inflate( 8 )
        .Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public string Cursor( Point2 point ) => Hit( point ) == CropHandle.None ? "default" : "crosshair";

    public Outcome Handle( InputEvent input ) => input switch
    {
        KeyEvent { Pressed: true } key => Key( key ),
        PointerButton { Button: MouseButton.Left } button => Button( button ),
        PointerMoved moved => Move( moved.Position ),
        InteractionCanceled or FocusChanged { Gained: false } => CancelDrag( ),
        _ => Outcome.Ignored
    };

    private Outcome Key( KeyEvent key ) => _app.HandleForwardedShortcut( key ) ??
                                           (key.Key switch
                                           {
                                               KeyCode.Enter => _app.Finish( true ),
                                               KeyCode.Escape => _app.Finish( false ),
                                               _ => Outcome.Ignored
                                           });

    private Outcome Button( PointerButton button )
    {
        if ( !button.Pressed )
        {
            Move( button.Position );
            _drag = null;

            return Outcome.Consumed;
        }

        var handle = Hit( button.Position );
        _drag = handle == CropHandle.None ? null : (PixelPoint( button.Position ), _crop, handle);

        return Outcome.Consumed;
    }

    private Outcome Move( Point2 point )
    {
        if ( _drag is { } drag )
        {
            _crop = ReviewGeometry.Drag( drag.Crop, new( 0, 0, _metadata.Width, _metadata.Height ), drag.Handle, drag.Point, PixelPoint( point ) );
        }

        return Outcome.Consumed;
    }

    private Outcome CancelDrag( )
    {
        if ( _drag is { } drag )
        {
            _crop = drag.Crop;
            _drag = null;
        }

        return Outcome.Consumed;
    }

    private Point2 PixelPoint( Point2 screen )
    {
        var local = _inverse.Transform( _app.Viewport.ToScene( screen ) );

        return new( _source.Left + local.X * _source.Width / _original.Size.Width, _source.Top + local.Y * _source.Height / _original.Size.Height );
    }

    private Point2 Screen( float x, float y )
    {
        var local = new Point2( (x - _source.Left) * _original.Size.Width / _source.Width, (y - _source.Top) * _original.Size.Height / _source.Height );
        var bounds = new Rect2( 0, 0, _original.Size.Width, _original.Size.Height );

        return _app.Viewport.ToScreen( _original
            .Placement.Transform( bounds )
            .Transform( local ) );
    }

    private (string Name, CropHandle Handle, Point2 Point)[] Grips( ) =>
    [
        ("nw", CropHandle.Left | CropHandle.Top, Screen( _crop.Left, _crop.Top )),
        ("ne", CropHandle.Right | CropHandle.Top, Screen( _crop.Right, _crop.Top )),
        ("se", CropHandle.Right | CropHandle.Bottom, Screen( _crop.Right, _crop.Bottom )),
        ("sw", CropHandle.Left | CropHandle.Bottom, Screen( _crop.Left, _crop.Bottom )),
        ("n", CropHandle.Top, Screen( (_crop.Left + _crop.Right) / 2f, _crop.Top )),
        ("e", CropHandle.Right, Screen( _crop.Right, (_crop.Top + _crop.Bottom) / 2f )),
        ("s", CropHandle.Bottom, Screen( (_crop.Left + _crop.Right) / 2f, _crop.Bottom )),
        ("w", CropHandle.Left, Screen( _crop.Left, (_crop.Top + _crop.Bottom) / 2f ))
    ];

    private CropHandle Hit( Point2 point ) => Grips( )
        .FirstOrDefault( grip => MathF.Abs( point.X - grip.Point.X ) <= 6 && MathF.Abs( point.Y - grip.Point.Y ) <= 6 ).Handle;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( Snapshot != _original )
        {
            builder.Add( new( new( NodeLayer.Live, LocalNames.ImageCropCutAway, 0 ), _app.Kinds.WorldBounds( _original, _app.ShapeContext ), NodeSpace.World,
                new ImageCropVisual( _original, Snapshot ) ) );
        }

        foreach ( var grip in Grips( ) )
        {
            builder.Add( new( new( NodeLayer.Live, LocalNames.NodeOwnersImageCrop + grip.Name, 0 ), Rect2
                .FromPoints( grip.Point, grip.Point )
                .Inflate( 4 ), NodeSpace.Screen, new WidgetVisual( WidgetKind.Handle, "" ) ) );
        }

        builder.Add( new( new( NodeLayer.Chrome, LocalNames.ImageCropHint, 0 ),
            new( 8, _app.Viewport.Size.Height - 60, MathF.Min( _app.Viewport.Size.Width - 8, 340 ), _app.Viewport.Size.Height - 34 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Tooltip, _app.UiText.Canvas.CropHint ) ) );
    }

    public long? NextDeadline( long now ) => null;
}

/// <summary>The crop's geometry, its preview and finishing or forwarding its keys.</summary>
internal interface IImageCropContext : IViewportRead, IShapeGeometry, IInteractionText
{
    Outcome? HandleForwardedShortcut( KeyEvent key );

    void Preview( ImageCropSurface crop, ShapeId id, Func<Shape> shape );

    Outcome Finish( bool keep );
}

file static class LocalNames
{
    internal const string ImageCrop = "image-crop";

    internal const string ImageCropCutAway = "image-crop:cut-away";

    internal const string ImageCropHint = "image-crop:hint";

    internal const string NodeOwnersImageCrop = "image-crop:";
}
