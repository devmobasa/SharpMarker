using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Widgets;

/// <summary>How a control presents itself in a panel. <see cref="Default"/> keeps the established toolbar and popup look.</summary>
public enum WidgetLook
{
    Default,

    /// <summary>A menu row with its icon before its label.</summary>
    IconRow,

    /// <summary>A square icon button with a hover plate; its tooltip names it.</summary>
    Icon,

    /// <summary>One choice of a segmented control: a small plate, filled with the accent when checked.</summary>
    Segment,

    /// <summary>A small secondary text button, such as "Remove background" beside a colour.</summary>
    Link,

    /// <summary>A row-wide action with a leading icon column and its label.</summary>
    Action,

    /// <summary>A compact text button with a raised plate, for short rows of related commands.</summary>
    Pill,

    /// <summary>A colour chip: a centred rounded square that sets the colour of the row above.</summary>
    Chip,

    /// <summary>An on/off option: a small box, ticked when on, then its label.</summary>
    Check,

    /// <summary>One of several options of which exactly one holds: a small ring, with a dot in it when chosen, then its label.</summary>
    Radio,

    /// <summary>The first row of a submenu, which returns to the parent.</summary>
    Back,

    /// <summary>A board paper tile: the board's colour with the paper its icon key names, such as "paper.grid", ringed when chosen.</summary>
    Paper,

    /// <summary>A numbered tool snapshot with an icon and a corner colour swatch; an empty one keeps only its dim number.</summary>
    PresetSlot,

    /// <summary>A toolbar button that names itself: an icon, then its label, with the plate of the icon buttons beside it.</summary>
    IconLabel,

    /// <summary>A left-aligned text button with an optional icon and a hover plate, such as a grid row's label that toggles the row.</summary>
    RowLabel,

    /// <summary>
    /// A row of a key list, such as Help's: its label, a check when it is checked, then each of its keys in a keycap of its own, as the
    /// palette shows them. Only the row under the pointer or the keyboard has a plate.
    /// </summary>
    ListRow
}

public abstract record Widget( string Id )
{
    public WidgetLook Look { get; init; }

    /// <summary>Opens a fly-out or submenu; an icon button shows a small corner mark.</summary>
    public bool Opens { get; init; }

    /// <summary>Height in a <see cref="List"/> or <see cref="Column"/>; rows without one share the remaining height.</summary>
    public float? PreferredHeight { get; init; }

    public string? Shortcut { get; init; }

    public bool Destructive { get; init; }

    public string? IconKey { get; init; }

    public float? PreferredWidth { get; init; }

    public Rgba? Color { get; init; }

    public string Label { get; init; } = "";

    public bool Enabled { get; init; } = true;

    /// <summary>The control sits in the column that is in use now, which the painter tints, such as the current layout's column of a grid.</summary>
    public bool Current { get; init; }

    public string? Hint { get; init; }

    /// <summary>Something needs attention, such as a colour hard to see on the board; the painter marks it with a small orange dot.</summary>
    public bool Warning { get; init; }

    public virtual bool Focusable => Enabled;

    public virtual ImmutableArray<Widget> Children => [];

    /// <summary>What the painter draws the widget as, one of <see cref="WidgetKind"/>; renaming a widget record never changes it.</summary>
    public abstract WidgetKind Kind { get; }
}

public sealed record Row( string Id, ImmutableArray<Widget> Items ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Row;

    public float Gap { get; init; }

    public bool Panel { get; init; }

    /// <summary>Space inside the row before its first item and after its last, part of the panel behind it.</summary>
    public float Padding { get; init; }

    /// <summary>Space above and below the children, kept inside the row's panel.</summary>
    public float VerticalPadding { get; init; }

    public bool FitContent { get; init; }

    /// <summary>The row is one line of a grid, so the arrow keys move along it and to the same column of the next grid row.</summary>
    public bool Grid { get; init; }

    /// <summary>Where fitted content sits in spare width: 0 at the left, 0.5 centred, 1 at the right.</summary>
    public float Align { get; init; }

    /// <summary>Items with a preferred width keep exactly that width, left to right; the others share what remains.</summary>
    public bool Packed { get; init; }

    public override bool Focusable => false;

    public override ImmutableArray<Widget> Children => Items;
}

public sealed record Column( string Id, ImmutableArray<Widget> Items ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Column;

    public float Gap { get; init; }

    public override bool Focusable => false;

    public override ImmutableArray<Widget> Children => Items;
}

public sealed record Stack( string Id, ImmutableArray<Widget> Items ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Stack;

    public override bool Focusable => false;

    public override ImmutableArray<Widget> Children => Items;
}

public sealed record Button( string Id, string Command ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Button;
}

public sealed record Toggle( string Id, string Command, bool Checked ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Toggle;
}

public sealed record Swatch : Widget
{
    public override WidgetKind Kind => WidgetKind.Swatch;

    public Swatch( string id, Rgba color ) : base( id ) => base.Color = color;

    public bool Selected { get; init; }

    public new Rgba Color => base.Color!.Value;
}

public sealed record TextField( string Id, string Text ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.TextField;
}

public sealed record List( string Id, ImmutableArray<Widget> Items, int Offset = 0, int VisibleRows = 8 ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.List;

    public override bool Focusable => false;

    public override ImmutableArray<Widget> Children =>
    [
        .. Items
            .Skip( Offset )
            .Take( VisibleRows )
    ];
}

public sealed record Tooltip( string Id, string Text ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Tooltip;

    public override bool Focusable => false;
}

public sealed record Popover( string Id, ImmutableArray<Widget> Items ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Popover;

    public override bool Focusable => false;

    public override ImmutableArray<Widget> Children => Items;

    public static Rect2 Anchor( Rect2 anchor, Size2 desired, Size2 viewport )
    {
        var width = MathF.Min( desired.Width, viewport.Width );
        var height = MathF.Min( desired.Height, viewport.Height );
        var x = Math.Clamp( anchor.Left, 0, viewport.Width - width );
        var y = anchor.Bottom + 8 + height <= viewport.Height ? anchor.Bottom + 8 : MathF.Max( 0, anchor.Top - height - 8 );

        return new( x, y, x + width, y + height );
    }
}

public sealed record Separator( string Id ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Separator;

    public override bool Focusable => false;
}

/// <summary>A small muted uppercase heading with a thin rule above it, which starts a panel section.</summary>
public sealed record SectionHeader( string Id ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.SectionHeader;

    public override bool Focusable => false;
}

/// <summary>
/// Static text that never takes focus: a row label in the label column, or, when <see cref="Muted"/>, a small hint such as the
/// reason a row is unavailable, which wraps within its row.
/// </summary>
public sealed record Caption( string Id ) : Widget( Id )
{
    /// <summary>A muted caption is painted as a hint, smaller and dimmer than a row label.</summary>
    public override WidgetKind Kind => Muted ? WidgetKind.CaptionHint : WidgetKind.Caption;

    public bool Muted { get; init; }

    /// <summary>The text sits in the middle of its bounds, as a grid column's heading does, instead of in the label column.</summary>
    public bool Centered { get; init; }

    public override bool Focusable => false;
}

/// <summary>A grip that starts a drag, such as the handle of a row that can be reordered. Keys reorder through other controls.</summary>
public sealed record Handle( string Id ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.DragGrip;

    public override bool Focusable => false;
}

/// <summary>Empty space in a packed row, such as the label column before a row of chips.</summary>
public sealed record Spacer( string Id ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Spacer;

    public override bool Focusable => false;
}

/// <summary>
/// A colour property: its label, a swatch and the hex value (or "None", or "Mixed"). Activating it opens the colour picker for
/// the property named by <see cref="Command"/>.
/// </summary>
public sealed record ColorField( string Id, string Command, Rgba? Value ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.ColorField;

    public bool Mixed { get; init; }

}
