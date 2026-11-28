using Avalonia.Media;

namespace Tessera;

/// <summary>The kit boundary: shared values become Avalonia values once when an appearance is built.</summary>
internal static class TokenAdapter
{
    internal static Color Color( Tokens.ArgbColor value ) => new( value.A, value.R, value.G, value.B );

    internal static Tokens.ArgbColor Color( Color value ) => new( value.A, value.R, value.G, value.B );

    internal static TextRole Text( Tokens.TextRole value ) => new( value.Size, value.LineHeight, ( FontWeight ) value.Weight );

    private static StatusColors Status( Tokens.StatusColors value ) => new( Color( value.Foreground ), Color( value.Fill ), Color( value.Border ) );

    internal static TesseraPalette Palette( Tokens.TesseraPalette value ) => new( )
    {
        Page = Color( value.Page ),
        Sunken = Color( value.Sunken ),
        Surface = Color( value.Surface ),
        Raised = Color( value.Raised ),
        Control = Color( value.Control ),
        ControlHover = Color( value.ControlHover ),
        ControlPressed = Color( value.ControlPressed ),
        Input = Color( value.Input ),
        InputHover = Color( value.InputHover ),
        Text = Color( value.Text ),
        TextMuted = Color( value.TextMuted ),
        TextFaint = Color( value.TextFaint ),
        TextOnAccent = Color( value.TextOnAccent ),
        TextAccent = Color( value.TextAccent ),
        BorderMuted = Color( value.BorderMuted ),
        Border = Color( value.Border ),
        BorderStrong = Color( value.BorderStrong ),
        Accent = Color( value.Accent ),
        AccentHover = Color( value.AccentHover ),
        AccentPressed = Color( value.AccentPressed ),
        Focus = Color( value.Focus ),
        Hover = Color( value.Hover ),
        Pressed = Color( value.Pressed ),
        Selected = Color( value.Selected ),
        TextSelection = Color( value.TextSelection ),
        Track = Color( value.Track ),
        TrackHover = Color( value.TrackHover ),
        Knob = Color( value.Knob ),
        Scrim = Color( value.Scrim ),
        DangerAction = Color( value.DangerAction ),
        DangerActionHover = Color( value.DangerActionHover ),
        Success = Status( value.Success ),
        Warning = Status( value.Warning ),
        Danger = Status( value.Danger ),
        Info = Status( value.Info )
    };
}
