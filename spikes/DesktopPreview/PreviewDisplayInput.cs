using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.DesktopPreview;

/// <summary>One current placement of a native output. A handle can be reused, so queued input carries this revision as well as the handle.</summary>
internal sealed record PreviewInputOutput( PreviewDisplay Display, long Revision )
{
    internal Point2 MapFrom( PreviewInputOutput source, Point2 position )
    {
        if ( ReferenceEquals( source, this ) )
        {
            return position;
        }

        var sourceBounds = source.Display.Bounds;
        var bounds = Display.Bounds;
        var x = (( double ) sourceBounds.X - bounds.X + position.X * source.Display.LayoutScale) / Display.LayoutScale;
        var y = (( double ) sourceBounds.Y - bounds.Y + position.Y * source.Display.LayoutScale) / Display.LayoutScale;

        return new( ( float ) x, ( float ) y );
    }
}

/// <summary>Uses a single keyboard and pointer owner even when several outputs have placements in the same desktop.</summary>
internal sealed class PreviewDisplayInput
{
    private Dictionary<nint, PreviewInputOutput> _outputs = [];

    private long _revision;

    private PointerContact? _contact;

    internal PreviewInputOutput? KeyboardOwner { get; private set; }

    internal bool HasContact => _contact is not null;

    /// <summary>Returns whether the owner must cancel its gesture. Nothing queued with the retired placement can continue it.</summary>
    internal bool Reconcile( IReadOnlyList<PreviewDisplay> displays )
    {
        var next = new Dictionary<nint, PreviewInputOutput>( displays.Count );
        foreach ( var group in displays.GroupBy( display => display.Id ) )
        {
            if ( group.Take( 2 ).Count( ) != 1 )
            {
                continue;
            }

            var display = group.First( );
            var current = _outputs.GetValueOrDefault( display.Id );
            next.Add( display.Id, current is not null && SamePlacement( current.Display, display ) ? current : new( display, ++_revision ) );
        }

        _outputs = next;
        if ( !IsCurrent( KeyboardOwner ) )
        {
            KeyboardOwner = null;
        }

        if ( _contact is not { } contact || IsCurrent( contact.Output ) )
        {
            return false;
        }

        _contact = null;

        return true;
    }

    internal PreviewInputOutput? Output( nint id ) => _outputs.GetValueOrDefault( id );

    internal bool SelectKeyboard( PreviewInputOutput? output )
    {
        if ( output is not null && !IsCurrent( output ) ||
             _contact is { } contact && !ReferenceEquals( contact.Output, output ) )
        {
            return false;
        }

        KeyboardOwner = output;

        return true;
    }

    internal bool OwnsKeyboard( PreviewInputOutput? output ) => output is not null && ReferenceEquals( output, KeyboardOwner );

    internal bool TryButton( PreviewInputOutput? source, object pointer, MouseButton button, bool pressed, Point2 local, out Point2 position )
    {
        position = default;
        if ( source is null || !IsCurrent( source ) )
        {
            return false;
        }

        var mask = ( PointerButtons ) (1 << ( int ) button);
        if ( _contact is not { } contact )
        {
            if ( !pressed || !OwnsKeyboard( source ) )
            {
                return false;
            }

            _contact = new( source, pointer, mask );
            position = local;

            return true;
        }

        if ( !ReferenceEquals( contact.Pointer, pointer ) || pressed == ((contact.Buttons & mask) != 0) )
        {
            return false;
        }

        var buttons = pressed ? contact.Buttons | mask : contact.Buttons & ~mask;
        _contact = buttons == PointerButtons.None ? null : contact with { Buttons = buttons };
        position = contact.Output.MapFrom( source, local );

        return true;
    }

    internal PreviewInputOutput? PointerTarget( PreviewInputOutput? source, object pointer, bool buttonsHeld = false )
    {
        if ( !IsCurrent( source ) )
        {
            return null;
        }

        if ( _contact is { } contact )
        {
            return ReferenceEquals( contact.Pointer, pointer ) ? contact.Output : null;
        }

        return !buttonsHeld && OwnsKeyboard( source ) ? source : null;
    }

    internal bool CancelCapture( PreviewInputOutput? source, object pointer )
    {
        if ( _contact is not { } contact || !ReferenceEquals( contact.Output, source ) || !ReferenceEquals( contact.Pointer, pointer ) )
        {
            return false;
        }

        _contact = null;

        return true;
    }

    internal void ResetPointer( ) => _contact = null;

    private bool IsCurrent( PreviewInputOutput? output ) => output is not null && ReferenceEquals( Output( output.Display.Id ), output );

    private static bool SamePlacement( PreviewDisplay a, PreviewDisplay b ) =>
        a.HasSameGeometry( b ) && string.Equals( a.WindowsIdentity?.TargetId, b.WindowsIdentity?.TargetId, StringComparison.OrdinalIgnoreCase );

    private sealed record PointerContact( PreviewInputOutput Output, object Pointer, PointerButtons Buttons );
}
