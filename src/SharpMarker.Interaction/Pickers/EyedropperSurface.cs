using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// The next click samples the screen. Started from the picker, the colour goes to the picker; started on its own, it applies
/// straight away, and the key that started it cancels it as Escape does. Wayscriber's loupe sits beside the pointer; the painter shows it
/// only where the overlay's pixel under the pointer is opaque, where the click takes that pixel rather than the desktop through it.
/// </summary>
internal sealed class EyedropperSurface( OperationContext app, OperationId operation, bool alone = false ) : ILocalizedCommandRefusal
{
    private bool _sampled;

    /// <summary>Where the pointer last moved, until the click; the hint keeps out of its way and the loupe sits beside it.</summary>
    private Point2 _pointer = app.Pointer;

    internal bool Alone => alone;

    public SurfaceId Id { get; } = new( SurfaceNames.Eyedropper );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 60;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Eyedropper.CloseTheColorPickerFirst;

    public Outcome? HandleCommand( string name ) => alone && name == CommandNames.PickScreenColor ? Cancel( ) : null;

    public bool Contains( Point2 point ) => true;

    public string Cursor( Point2 point ) => "crosshair";

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is KeyEvent { Pressed: true } key && (key.Key == KeyCode.Escape || alone && app.Bound( key, CommandNames.PickScreenColor )) )
        {
            return Cancel( );
        }

        // After the click the hint and the loupe hold still until the pick completes: moving them could cover the point being read.
        if ( input is PointerMoved moved )
        {
            if ( !_sampled )
            {
                _pointer = moved.Position;
            }

            return Outcome.Consumed;
        }

        if ( !_sampled && input is PointerButton { Pressed: true, Button: MouseButton.Left } press )
        {
            _sampled = true;
            _pointer = press.Position;

            return Outcome.With( new SampleScreen( operation, press.Position ) );
        }

        return Outcome.Consumed;
    }

    private Outcome Cancel( )
    {
        app.Close( Id );

        return app
            .Cancel( OperationSlot.ColorSample )
            .Combine( Outcome.With( new SetCursor( "default" ) ) );
    }

    /// <summary>
    /// The hint sits at the bottom, or at the top while the pointer is in the bottom quarter: the pick reads what is shown, so the hint must
    /// never cover the target. Its node is bounded to the strip it paints, so the loupe moving above it repaints only the loupe. The loupe
    /// sits beside the pointer, never over it.
    /// </summary>
    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var height = _pointer.Y > layout.Viewport.Height * 0.75f ? HintBand : layout.Viewport.Height;
        var hint = HintStrip.In( new( 0, 0, layout.Viewport.Width, height ) );
        builder.Add( new( new( NodeLayer.Overlay, SurfaceNames.Eyedropper, 0 ), hint, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Eyedropper, app.UiText.Eyedropper.ClickAnywhereToPickItsColourEscCancels ) ) );

        LoupeVisual.Add( builder, LocalNames.Loupe, _pointer, LoupeVisual.Panel( _pointer, layout.Viewport ), LoupeSource.Screen );
    }

    /// <summary>The band at the top whose hint strip, 70 to 34 pixels above its bottom, stays clear of the top edge.</summary>
    private const float HintBand = 104;

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const string Loupe = "eyedropper:loupe";
}
