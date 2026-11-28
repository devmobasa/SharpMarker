using System.Globalization;

namespace SharpMarker.Config;

public abstract class DragShortcutText
{
    public abstract string None { get; }

    public abstract string DragWith { get; }

    public abstract string ApplyDrag { get; }

    public abstract string ChooseDragHint { get; }

    public abstract string EditDrags { get; }

    public abstract string SuggestKeys { get; }

    public abstract string SuggestHelp { get; }

    public abstract string SuggestKeywords { get; }

    public abstract string HintKeywords { get; }

    public abstract string ShapeDragHint { get; }

    public abstract string ApplyKeys { get; }

    public abstract string Cancel { get; }

    public abstract string Gesture( DragShortcutBinding binding );

    public abstract string EditToolDrags( string tool );

    public abstract string DrawsOne( string keys, string drags );

    public abstract string Assigned( string gesture, string tool, string? displaced );

    public abstract string Suggestion( string tool, string key, string? owner, bool alreadyBound );

    public static string Modifier( DragModifier modifier ) => modifier switch
    {
        DragModifier.Shift => "Shift",
        DragModifier.Ctrl => "Ctrl",
        DragModifier.CtrlShift => "Ctrl+Shift",
        DragModifier.Tab => "Tab",
        _ => ""
    };
}

public sealed class EnglishDragShortcutText : DragShortcutText
{
    private readonly string _drag;

    private readonly string _right;

    private readonly string _middle;

    private readonly string _now;

    private readonly string _also;

    private readonly string _assigned;

    private readonly string _displaced;

    private readonly string _suggest;

    private readonly string _taken;

    private readonly string _bound;

    private readonly string _left;

    private readonly string _editToolDrags;

    public EnglishDragShortcutText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ApplyDrag = transform( "Apply drag shortcut" );
        ChooseDragHint = transform( "Tab: choose a drag · arrows: change · Enter: apply · Escape: cancel" );
        _left = transform( "Left" );
        _editToolDrags = transform( "Edit in Drawing · {0}" );
        None = transform( "none" );
        DragWith = transform( "Drag with" );
        EditDrags = transform( "Edit in Drawing" );
        SuggestKeys = transform( "Suggest keys for shape tools" );
        SuggestHelp = transform( "Preview free single keys for unbound shape tools. Apply edits the draft; Discard undoes it." );
        SuggestKeywords = transform( "suggest assign shape tools line arrow rectangle ellipse polygon keyboard shortcuts" );
        HintKeywords = transform( "drag shortcut modifier cursor pointer badge preview" );
        ShapeDragHint = transform( "During a shape drag, Ctrl/Shift colour keys and +/- replace defaults when enabled. Your chords keep their commands." );
        ApplyKeys = transform( "Apply suggested keys" );
        Cancel = transform( "Cancel" );
        _drag = transform( "{0} + drag" );
        _right = transform( "Right drag" );
        _middle = transform( "Middle drag" );
        _now = transform( "Now: no key · {0} draws one" );
        _also = transform( "Also: {0} draws one" );
        _assigned = transform( "{0}: {1}" );
        _displaced = transform( " · replaces {0}" );
        _suggest = transform( "{0}: assign {1}" );
        _taken = transform( "{0}: skip {1} (used by {2})" );
        _bound = transform( "{0}: skip (already has a key)" );
    }

    public override string None { get; }

    public override string DragWith { get; }

    public override string ApplyDrag { get; }

    public override string ChooseDragHint { get; }

    public override string EditDrags { get; }

    public override string SuggestKeys { get; }

    public override string SuggestHelp { get; }

    public override string SuggestKeywords { get; }

    public override string HintKeywords { get; }

    public override string ShapeDragHint { get; }

    public override string ApplyKeys { get; }

    public override string Cancel { get; }

    public override string Gesture( DragShortcutBinding binding )
    {
        var modifier = Modifier( binding.Modifier );
        var button = binding.Button switch
        {
            DragSettingNames.Right => _right,
            DragSettingNames.Middle => _middle,
            _ => null
        };

        if ( button is not null )
        {
            return modifier.Length == 0 ? button : modifier + " + " + button;
        }

        return string.Format( CultureInfo.InvariantCulture, _drag, modifier.Length == 0 ? _left : modifier );
    }

    public override string DrawsOne( string keys, string drags ) => string.Format( CultureInfo.InvariantCulture, keys.Length == 0 ? _now : _also, drags );

    public override string EditToolDrags( string tool ) => string.Format( CultureInfo.InvariantCulture, _editToolDrags, tool );

    public override string Assigned( string gesture, string tool, string? displaced )
    {
        var assigned = string.Format( CultureInfo.InvariantCulture, _assigned, gesture, tool );
        if ( displaced is not null )
        {
            assigned += string.Format( CultureInfo.InvariantCulture, _displaced, displaced );
        }

        return assigned;
    }

    public override string Suggestion( string tool, string key, string? owner, bool alreadyBound )
    {
        if ( alreadyBound )
        {
            return string.Format( CultureInfo.InvariantCulture, _bound, tool );
        }

        var format = owner is null ? _suggest : _taken;

        return string.Format( CultureInfo.InvariantCulture, format, tool, key, owner );
    }
}
