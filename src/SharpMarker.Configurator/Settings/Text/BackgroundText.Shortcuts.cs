namespace SharpMarker.Configurator;

public abstract partial class BackgroundText
{
    public abstract string ApplyShortcut { get; }

    public abstract string ReadShortcut { get; }

    public abstract string ShortcutInitial { get; }

    public abstract string ShortcutInvalid { get; }

    public abstract string ShortcutMissing { get; }

    public abstract string ShortcutUnknown { get; }

    public abstract string ShortcutUnassigned { get; }

    public abstract string ShortcutUnavailable { get; }

    public abstract string PortalShortcut { get; }

    public abstract string ManualShortcut { get; }

    public abstract string ShortcutFailed { get; }

    public abstract string ShortcutLauncherMissing { get; }
}

public sealed partial class EnglishBackgroundText : BackgroundText
{
    public override string ApplyShortcut => _shortcutText( "Apply shortcut" );

    public override string ReadShortcut => _shortcutText( "Read shortcut" );

    public override string ShortcutInitial => _shortcutText( "Read the shortcut configured for this desktop. Apply saves the current settings too." );

    public override string ShortcutInvalid => _shortcutText(
        "Invalid shortcut. Use A-Z, 0-9, F1-F35, space, Return, Tab, Escape, BackSpace, Delete, Insert, Home, End, Page_Up, Page_Down, " +
        "Up, Down, Left, Right, Print, Pause, plus, minus, equal, comma, period, slash, backslash, semicolon, apostrophe, grave, bracketleft, bracketright. " +
        "Modifiers: Ctrl, Shift, Alt, Super. Leave blank to use the default." );

    public override string ShortcutMissing => _shortcutText( "No shortcut configured." );

    public override string ShortcutUnknown => _shortcutText( "Actual shortcut unknown. No daemon reply is available; start the daemon and read again." );

    public override string ShortcutUnassigned => _shortcutText(
        "Registered, no key assigned. Assign Show or hide overlay in the desktop's global shortcut settings." );

    public override string ShortcutUnavailable => _shortcutText(
        "The daemon has no active toggle shortcut. Check the portal and assign a key in the desktop's global shortcut settings." );

    public override string PortalShortcut => _shortcutText( "Preferred shortcut saved. The portal may ask you to confirm; it chooses the final key." );

    public override string ManualShortcut => _shortcutText( "Automatic setup is unavailable. Add a compositor binding, for example in hyprland.conf:" );

    public override string ShortcutFailed => _shortcutText( "The shortcut could not be read or applied." );

    public override string ShortcutLauncherMissing => _shortcutText(
        "GNOME needs an absolute path to Wayscriber. Install Wayscriber, then apply the shortcut again." );

    private readonly Func<string, string> _shortcutText;
}
