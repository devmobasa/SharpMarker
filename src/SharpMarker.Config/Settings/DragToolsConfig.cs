using System.Text.Json.Serialization;

namespace SharpMarker.Config;

/// <summary>Tools that finish in one pointer gesture. Polygon uses the generated polygon, never the click-to-add freeform draft.</summary>
public enum DragTool
{
    [JsonStringEnumMemberName( DragSettingNames.Default )]
    Default,
    Select,
    Pen,
    ShapePen,
    Highlighter,
    Line,
    Arrow,
    Rectangle,
    Ellipse,
    Polygon,
    Callout,
    Stamp,
    Eraser,
    Redaction
}

public enum DragModifier
{
    None, Shift, Ctrl, CtrlShift, Tab
}

public sealed record DragBinding( DragTool Tool, string? Color );

/// <summary>Default inherits the flat mapping on the left and preserves the built-in action on the other buttons.</summary>
public sealed record DragButtonConfig
{
    public DragTool DragTool { get; init; }

    public string? DragColor { get; init; }

    public DragTool ShiftDragTool { get; init; }

    public string? ShiftDragColor { get; init; }

    public DragTool CtrlDragTool { get; init; }

    public string? CtrlDragColor { get; init; }

    public DragTool CtrlShiftDragTool { get; init; }

    public string? CtrlShiftDragColor { get; init; }

    public DragTool TabDragTool { get; init; }

    public string? TabDragColor { get; init; }

    public DragBinding Binding( DragModifier modifier ) => modifier switch
    {
        DragModifier.Shift => new( ShiftDragTool, ShiftDragColor ),
        DragModifier.Ctrl => new( CtrlDragTool, CtrlDragColor ),
        DragModifier.CtrlShift => new( CtrlShiftDragTool, CtrlShiftDragColor ),
        DragModifier.Tab => new( TabDragTool, TabDragColor ),
        _ => new( DragTool, DragColor )
    };

    public DragButtonConfig Normalize( ) => this with
    {
        DragTool = DragToolValues.Normalize( DragTool ),
        ShiftDragTool = DragToolValues.Normalize( ShiftDragTool ),
        CtrlDragTool = DragToolValues.Normalize( CtrlDragTool ),
        CtrlShiftDragTool = DragToolValues.Normalize( CtrlShiftDragTool ),
        TabDragTool = DragToolValues.Normalize( TabDragTool ),
        DragColor = DragToolValues.Color( DragColor ),
        ShiftDragColor = DragToolValues.Color( ShiftDragColor ),
        CtrlDragColor = DragToolValues.Color( CtrlDragColor ),
        CtrlShiftDragColor = DragToolValues.Color( CtrlShiftDragColor ),
        TabDragColor = DragToolValues.Color( TabDragColor )
    };
}

public sealed record DragToolsConfig
{
    public DragButtonConfig Left { get; init; } = new( );

    public DragButtonConfig Right { get; init; } = new( );

    public DragButtonConfig Middle { get; init; } = new( );

    public DragToolsConfig Normalize( ) => this with { Left = Left.Normalize( ), Right = Right.Normalize( ), Middle = Middle.Normalize( ) };
}

public static class DragToolValues
{
    public static DragTool Normalize( DragTool value, DragTool fallback = DragTool.Default ) => Enum.IsDefined( value ) ? value : fallback;

    public static DragTool Flat( DragTool value, DragTool fallback ) => value == DragTool.Default ? fallback : Normalize( value, fallback );

    public static string? Color( string? value ) => !string.IsNullOrWhiteSpace( value ) && IsColor( value ) ? value.Trim( ) : null;

    public static bool IsColor( string? value )
    {
        if ( string.IsNullOrWhiteSpace( value ) )
        {
            return true;
        }

        var text = value.Trim( );
        if ( text.ToLowerInvariant( ) is TokenNames.Red or TokenNames.Green or TokenNames.Blue or TokenNames.Yellow or TokenNames.Orange or
             TokenNames.Pink or TokenNames.Purple or TokenNames.White or TokenNames.Black )
        {
            return true;
        }

        return HexColors.IsValid( text );
    }
}
