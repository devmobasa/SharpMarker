using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Notices;

/// <summary>A surface that shows one operation's progress; the owner removes it once its slot is no longer busy.</summary>
internal interface IOperationSurface : ISurface
{
    OperationSlot Slot { get; }
}

internal sealed class ProgressSurface( OperationContext app, OperationSlot slot, Func<UiText, string>? label = null ) : IOperationSurface
{
    private readonly OperationSpec _spec = OperationSpecs.For( slot );

    public OperationSlot Slot => slot;

    private bool _pressed;

    private Rect2 Bounds
    {
        get
        {
            var width = MathF.Min( 320, MathF.Max( 0, app.Size.Width - 16 ) );
            var height = MathF.Min( 96, MathF.Max( 0, app.Size.Height - 16 ) );
            var left = (app.Size.Width - width) / 2;
            var top = (app.Size.Height - height) / 2;

            return new( left, top, left + width, top + height );
        }
    }

    private Rect2 CancelBounds => new( MathF.Max( Bounds.Left, Bounds.Right - 88 ), MathF.Max( Bounds.Top, Bounds.Bottom - 36 ),
        Bounds.Right - MathF.Min( 8, Bounds.Width ), Bounds.Bottom - MathF.Min( 8, Bounds.Height ) );

    private string Label => label?.Invoke( app.UiText ) ?? app.UiText.Operations.Labels[slot];

    public SurfaceId Id => _spec.Surface;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.HidePresentation;

    public int StackOrder => 60;

    public bool WantsKeys => true;

    public bool Contains( Point2 point ) => true;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            return app.Cancel( slot );
        }

        // The panel takes its presses without capturing them, so the end of a press it never sees released comes as a lost focus or as the
        // pointer leaving it; the Cancel button is no longer drawn pressed, and a release later is no click.
        if ( input is InteractionCanceled or FocusChanged { Gained: false } or PointerLeft )
        {
            _pressed = false;

            return Outcome.Consumed;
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
        }

        return Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 0 ), Bounds, NodeSpace.Screen, new WidgetVisual( WidgetKind.Panel, "" ) ) );
        var text = new Rect2( Bounds.Left + MathF.Min( 12, Bounds.Width ), Bounds.Top, Bounds.Right, MathF.Max( Bounds.Top, CancelBounds.Top ) );
        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 1 ), text, NodeSpace.Screen, new WidgetVisual( WidgetKind.Label, Label ) ) );
        builder.Add( new( new( NodeLayer.Overlay, _spec.Name, 2 ), CancelBounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, app.UiText.Feedback.Cancel, Pressed: _pressed ) ) );
    }

    public long? NextDeadline( long now ) => null;
}
