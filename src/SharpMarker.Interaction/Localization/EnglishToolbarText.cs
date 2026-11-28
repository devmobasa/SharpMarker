namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishToolbarText : ToolbarText
{
    public EnglishToolbarText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _restoreToolbar = transform( "Restore toolbar · {0}" );
        _dragHideDisplayKeyboard = transform( "Drag · {0} hide · {1} display · {2} keyboard" );
        Shapes = transform( "Shapes" );
        ShapesList = transform( "Shapes · rectangle, ellipse, polygons, redaction, sticky note, stamp" );
        Restore = transform( "Restore" );
        Move = transform( "Move" );
        UnpinToMoveTheToolbar = transform( "Unpin to move the toolbar" );
        Layout = transform( "Layout" );
        Pin = transform( "Pin" );
        LockPosition = transform( "Lock position" );
        _shapesFace = transform( "{0} · corner arrow for all shapes" );
        More = transform( "More" );
        MoreStyles = transform( "More styles…" );
    }

    public override string Shapes { get; }

    public override string ShapesList { get; }

    public override string Restore { get; }

    public override string Move { get; }

    public override string UnpinToMoveTheToolbar { get; }

    public override string Layout { get; }

    public override string Pin { get; }

    public override string LockPosition { get; }

    public override string More { get; }

    public override string MoreStyles { get; }
}
