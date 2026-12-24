using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Notices;

internal sealed class ExportProgressSurface( OperationContext app ) : IOperationSurface
{
    public OperationSlot Slot => OperationSlot.Export;

    public SurfaceId Id { get; } = OperationSpecs.For( OperationSlot.Export ).Surface;

    public int StackOrder => 25;

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.HitTransparent | SurfaceTraits.StaysOverPageChange;

    public bool WantsKeys => false;

    public bool WantsKey( KeyEvent key ) => key is { Key: KeyCode.Escape, Pressed: true };

    public bool Contains( Point2 point ) => false;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is KeyEvent { Key: KeyCode.Escape, Pressed: true } )
        {
            return app.Cancel( OperationSlot.Export );
        }

        return Outcome.Ignored;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
    }

    public long? NextDeadline( long now ) => null;
}
