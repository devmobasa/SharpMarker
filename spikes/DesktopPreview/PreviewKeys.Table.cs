using Avalonia.Input;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewKeys
{
    // XKB keeps the ordinary keypad operators distinct from symbols on the main keyboard. KP_Enter resolves to the shared Enter.
    private static uint? KeypadKeysym( KeyEventArgs args ) => (args.PhysicalKey, args.Key) switch
    {
        (PhysicalKey.NumPadAdd, _ ) or (_, Key.Add ) => KeypadSymbols.Add,
        (PhysicalKey.NumPadSubtract, _ ) or (_, Key.Subtract ) => KeypadSymbols.Subtract,
        (PhysicalKey.NumPadMultiply, _ ) or (_, Key.Multiply ) => KeypadSymbols.Multiply,
        (PhysicalKey.NumPadDivide, _ ) or (_, Key.Divide ) => KeypadSymbols.Divide,
        (_, Key.Decimal ) => args.AlternateKeyText == "," ? KeypadSymbols.Separator : KeypadSymbols.Decimal,
        (PhysicalKey.NumPadComma, _ ) or (_, Key.Separator ) => KeypadSymbols.Separator,
        (PhysicalKey.NumPadEqual, _ ) => KeypadSymbols.Equal,
        (PhysicalKey.NumPadEnter, _ ) => KeypadSymbols.Enter,
        _ => null
    };

    private static KeyCode NamedKey( Key key ) => key switch
    {
        Key.Escape => KeyCode.Escape,
        Key.Tab => KeyCode.Tab,
        Key.Return => KeyCode.Enter,
        Key.Back => KeyCode.Backspace,
        Key.Delete => KeyCode.Delete,
        Key.Space => KeyCode.Space,
        Key.Left => KeyCode.ArrowLeft,
        Key.Up => KeyCode.ArrowUp,
        Key.Right => KeyCode.ArrowRight,
        Key.Down => KeyCode.ArrowDown,
        Key.Home => KeyCode.Home,
        Key.End => KeyCode.End,
        Key.PageUp => KeyCode.PageUp,
        Key.PageDown => KeyCode.PageDown,
        Key.Apps => KeyCode.Menu,
        Key.F1 => KeyCode.F1,
        Key.F2 => KeyCode.F2,
        Key.F3 => KeyCode.F3,
        Key.F4 => KeyCode.F4,
        Key.F5 => KeyCode.F5,
        Key.F6 => KeyCode.F6,
        Key.F7 => KeyCode.F7,
        Key.F8 => KeyCode.F8,
        Key.F9 => KeyCode.F9,
        Key.F10 => KeyCode.F10,
        Key.F11 => KeyCode.F11,
        Key.F12 => KeyCode.F12,
        Key.F13 => KeyCode.F13,
        Key.F14 => KeyCode.F14,
        Key.F15 => KeyCode.F15,
        Key.F16 => KeyCode.F16,
        Key.F17 => KeyCode.F17,
        Key.F18 => KeyCode.F18,
        Key.F19 => KeyCode.F19,
        Key.F20 => KeyCode.F20,
        Key.F21 => KeyCode.F21,
        Key.F22 => KeyCode.F22,
        Key.F23 => KeyCode.F23,
        Key.F24 => KeyCode.F24,
        _ => KeyCode.None
    };

    // US-layout character identities for events without AlternateKeyText.
    private static KeyCode FallbackCharacter( Key key ) => key switch
    {
        Key.OemPlus => KeyCode.Equal,
        Key.OemMinus => KeyCode.Minus,
        Key.OemComma => KeyCode.Comma,
        Key.OemPeriod => KeyCode.Period,
        Key.OemQuestion => KeyCode.Slash,
        Key.OemSemicolon => KeyCode.Semicolon,
        Key.OemQuotes => KeyCode.Apostrophe,
        Key.OemTilde => KeyCode.Grave,
        Key.OemOpenBrackets => KeyCode.LeftBracket,
        Key.OemCloseBrackets => KeyCode.RightBracket,
        Key.OemPipe => KeyCode.Backslash,
        Key.A => KeyCode.A,
        Key.B => KeyCode.B,
        Key.C => KeyCode.C,
        Key.D => KeyCode.D,
        Key.E => KeyCode.E,
        Key.F => KeyCode.F,
        Key.G => KeyCode.G,
        Key.H => KeyCode.H,
        Key.I => KeyCode.I,
        Key.J => KeyCode.J,
        Key.K => KeyCode.K,
        Key.L => KeyCode.L,
        Key.M => KeyCode.M,
        Key.N => KeyCode.N,
        Key.O => KeyCode.O,
        Key.P => KeyCode.P,
        Key.Q => KeyCode.Q,
        Key.R => KeyCode.R,
        Key.S => KeyCode.S,
        Key.T => KeyCode.T,
        Key.U => KeyCode.U,
        Key.V => KeyCode.V,
        Key.W => KeyCode.W,
        Key.X => KeyCode.X,
        Key.Y => KeyCode.Y,
        Key.Z => KeyCode.Z,
        Key.D0 or Key.NumPad0 => KeyCode.Digit0,
        Key.D1 or Key.NumPad1 => KeyCode.Digit1,
        Key.D2 or Key.NumPad2 => KeyCode.Digit2,
        Key.D3 or Key.NumPad3 => KeyCode.Digit3,
        Key.D4 or Key.NumPad4 => KeyCode.Digit4,
        Key.D5 or Key.NumPad5 => KeyCode.Digit5,
        Key.D6 or Key.NumPad6 => KeyCode.Digit6,
        Key.D7 or Key.NumPad7 => KeyCode.Digit7,
        Key.D8 or Key.NumPad8 => KeyCode.Digit8,
        Key.D9 or Key.NumPad9 => KeyCode.Digit9,
        _ => KeyCode.None
    };
}

file static class KeypadSymbols
{
    internal const uint Enter = 0xff8d;

    internal const uint Multiply = 0xffaa;

    internal const uint Add = 0xffab;

    internal const uint Separator = 0xffac;

    internal const uint Subtract = 0xffad;

    internal const uint Decimal = 0xffae;

    internal const uint Divide = 0xffaf;

    internal const uint Equal = 0xffbd;
}
