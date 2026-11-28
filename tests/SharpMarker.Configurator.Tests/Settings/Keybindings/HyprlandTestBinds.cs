using System.Collections.Immutable;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator.Tests;

/// <summary>Hyprland binds and readings for the Keybindings tests, shaped like a Lua configuration's and a classic one's.</summary>
internal static class HyprlandTestBinds
{
    /// <summary>Shift+F10, which the context menu holds by default, taken by a Lua bind with a description.</summary>
    internal static readonly HyprlandBind ShiftF10 = Lua( HyprlandModifiers.Shift, "F10", "Copy current passage", "120" );

    /// <summary>Ctrl+Alt+Delete, which Delete page holds by default.</summary>
    internal static readonly HyprlandBind CtrlAltDelete = Lua( HyprlandModifiers.Ctrl | HyprlandModifiers.Alt, "DELETE", "Close all windows", "21" );

    /// <summary>F6, which passthrough holds by default, bound in Hyprland to Wayscriber's own passthrough.</summary>
    internal static readonly HyprlandBind F6 = Lua( HyprlandModifiers.None, "F6", "Toggle Wayscriber passthrough", "176" );

    /// <summary>A classic bind without a description, on a chord no command holds by default.</summary>
    internal static readonly HyprlandBind CtrlAltK = new( )
    {
        Modifiers = HyprlandModifiers.Ctrl | HyprlandModifiers.Alt,
        Key = "K",
        Dispatcher = "killactive"
    };

    internal static ImmutableArray<HyprlandBind> All { get; } = [ShiftF10, CtrlAltDelete, F6, CtrlAltK];

    internal static HyprlandKeyMap Map( params HyprlandBind[] binds ) => HyprlandKeyMap.From( binds );

    internal static HyprlandBindsReading Reading( params HyprlandBind[] binds ) => new( HyprlandBindsStatus.Read, [.. binds] );

    /// <summary>A source that answers at once, as a stand-in for the compositor.</summary>
    internal static HyprlandKeySource Source( HyprlandBindsReading reading ) => new( _ => Task.FromResult( reading ) );

    private static HyprlandBind Lua( HyprlandModifiers modifiers, string key, string description, string function ) => new( )
    {
        Modifiers = modifiers,
        Key = key,
        HasDescription = true,
        Description = description,
        Dispatcher = "__lua",
        Arg = function
    };
}
