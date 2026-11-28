using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

public sealed partial class InputRouter
{
    private bool _retractedLeft;

    internal bool IsGuarded( InputEvent input )
    {
        var surfaces = _stack.Items;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            if ( surfaces[index].GuardsInput( input ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The left press's claim owner, or its modal stop, without delivering input or changing routing state.</summary>
    internal SurfaceId? ResolveLeftPressOwner( Point2 point, Modifiers mods )
    {
        if ( _capture is not null )
        {
            return _capture.Id;
        }

        if ( _orphaned )
        {
            return null;
        }

        var surfaces = _stack.PointerItems;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            var surface = surfaces[index];
            if ( !surface.Traits.HasFlag( SurfaceTraits.HitTransparent ) &&
                 surface.ClaimPointer( SurfaceCoordinates.Local( surface, point ), MouseButton.Left, mods ) != Claim.None )
            {
                return surface.Id;
            }

            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                return surface.Id;
            }
        }

        return null;
    }

    /// <summary>Abandons a captured press and retires its synthetic left button without orphaning the next press.</summary>
    internal Outcome RetractPress( )
    {
        var surface = _capture;
        _capture = null;
        _retractedLeft |= _buttons.HasFlag( PointerButtons.Left );
        _buttons &= ~PointerButtons.Left;
        _orphaned = false;

        if ( surface is null )
        {
            return Outcome.Ignored;
        }

        return surface
            .Handle( new InteractionCanceled( _now, InteractionCanceled.Retracted ) )
            .Combine( Outcome.Consumed );
    }

    private bool DropRetractedRelease( PointerButton button )
    {
        if ( button.Button != MouseButton.Left )
        {
            return false;
        }

        var drop = _retractedLeft && !button.Pressed;
        _retractedLeft = false;

        return drop;
    }
}
