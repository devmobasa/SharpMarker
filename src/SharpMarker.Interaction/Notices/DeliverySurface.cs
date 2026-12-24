using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Notices;

/// <summary>Delivery owns only its cancel chip and Escape; the canvas remains interactive.</summary>
internal sealed class DeliverySurface( OperationContext app, OperationSlot slot, Func<UiText, string> label ) : IOperationSurface
{
    private readonly OperationSpec _spec = OperationSpecs.For( slot );

    public OperationSlot Slot => slot;

    internal Rect2 LayoutBounds => Bounds;

    private Rect2 Bounds => new( MathF.Max( 8, app.Size.Width - 460 ), MathF.Max( 0, app.Size.Height - 32 ), MathF.Max( 8, app.Size.Width - 8 ),
        MathF.Max( 0, app.Size.Height - 2 ) );

    private Rect2 CancelBounds => new( MathF.Max( Bounds.Left, Bounds.Right - 64 ), Bounds.Top, Bounds.Right, Bounds.Bottom );

    private bool _pressed;

    public SurfaceId Id => _spec.Surface;

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

    public int StackOrder => 21;

    public bool WantsKeys => false;

    public bool WantsKey( KeyEvent key ) => key is { Pressed: true, Key: KeyCode.Escape };

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point )
        ? button == MouseButton.Left && CancelBounds.Contains( point ) ? Claim.Capture : Claim.Consume
        : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            _pressed = false;

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            return app.Cancel( slot );
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            if ( button.Pressed )
            {
                _pressed = CancelBounds.Contains( button.Position );
            }
            else if ( _pressed )
            {
                _pressed = false;

                return CancelBounds.Contains( button.Position ) ? app.Cancel( slot ) : Outcome.Consumed;
            }

            return Outcome.Consumed;
        }

        return Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 0 ), Bounds, NodeSpace.Screen, new WidgetVisual( WidgetKind.Panel, "" ) ) );
        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 1 ), new( Bounds.Left + 8, Bounds.Top, CancelBounds.Left - 4, Bounds.Bottom ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Label, label( app.UiText ) ) ) );

        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 2 ), CancelBounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.ActionButton, app.UiText.Feedback.Cancel, Pressed: _pressed ) ) );
    }

    public long? NextDeadline( long now ) => null;
}
