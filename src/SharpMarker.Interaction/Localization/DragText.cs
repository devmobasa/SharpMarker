using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public abstract class DragText
{
    public abstract string ShapeStyleLabel { get; }

    public abstract string ShapeStyleHelp { get; }

    public abstract DragShortcutText Shortcuts { get; }

    public abstract IReadOnlyDictionary<DragTool, string> Tools { get; }

    public abstract string Left( DragBinding binding, bool selected );

    public abstract string Right( string label, DragBinding binding );

    public abstract string Middle( string label, DragBinding binding );
}

public sealed class EnglishDragText : DragText
{
    private readonly string _left;

    private readonly string _selected;

    private readonly string _right;

    private readonly string _middle;

    private readonly string _color;

    public EnglishDragText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Shortcuts = new EnglishDragShortcutText( transform );
        Tools = new EnglishConfigurationChoicesText( transform ).DragTools;
        _left = transform( "Left: {0}" );
        _selected = transform( "Left: {0} / selected tool" );
        _right = transform( "{0} · Right: {1}" );
        _middle = transform( "{0} · Middle: {1}" );
        _color = transform( "{0} ({1})" );
        ShapeStyleLabel = transform( "Shape drag" );
        ShapeStyleHelp = transform( "Ctrl/Shift colours, +/- replace defaults when on; your chords keep their commands." );
    }

    public override string ShapeStyleLabel { get; }

    public override string ShapeStyleHelp { get; }

    public override DragShortcutText Shortcuts { get; }

    public override IReadOnlyDictionary<DragTool, string> Tools { get; }

    public override string Left( DragBinding binding, bool selected ) =>
        string.Format( CultureInfo.InvariantCulture, selected ? _selected : _left, BindingLabel( binding ) );

    public override string Right( string label, DragBinding binding ) => AddButton( _right, label, binding );

    public override string Middle( string label, DragBinding binding ) => AddButton( _middle, label, binding );

    private string AddButton( string format, string label, DragBinding binding )
    {
        if ( binding.Tool == DragTool.Default )
        {
            return label;
        }

        return string.Format( CultureInfo.InvariantCulture, format, label, BindingLabel( binding ) );
    }

    private string BindingLabel( DragBinding binding )
    {
        var tool = Tools[binding.Tool];

        return binding.Color is { } color ? string.Format( CultureInfo.InvariantCulture, _color, tool, color ) : tool;
    }
}
