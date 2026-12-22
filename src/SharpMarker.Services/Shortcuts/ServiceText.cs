using System.Collections.Frozen;

namespace SharpMarker.Services.Shortcuts;

/// <summary>Immutable portal descriptions supplied at registration, never a process-wide current language.</summary>
public abstract class ServiceText
{
    public static ServiceText English { get; } = new EnglishServiceText( );

    public abstract IReadOnlyDictionary<string, string> Shortcuts { get; }

    public abstract string PortalBindingSetup { get; }

    /// <summary>Follows the reason a desktop portal gave no shortcuts, where the portal is older than the registry of application names.</summary>
    public abstract string PortalTakesNoName { get; }

    public abstract string TapOrHoldBinding { get; }

    public abstract string ClassicHoldBinding { get; }

    public abstract string OptionalDrawingBindings { get; }

    public abstract string GuardedChordInstructions { get; }

    public abstract string GuardedChordLuaOnly { get; }

    public abstract Images.FileChooserText FileChoosers { get; }

    public abstract string StartupFailureTitle { get; }
}

public sealed class EnglishServiceText : ServiceText
{
    public EnglishServiceText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        StartupFailureTitle = transform( "Wayscriber could not start" );
        PortalBindingSetup = transform( "Needs the desktop entry: wayscriber --install-desktop-entry, then restart the daemon." );
        PortalTakesNoName = transform( "This desktop portal cannot be told the application's name, which may be the reason." );
        TapOrHoldBinding = transform( "Tap to switch drawing on or off. Hold to draw until you release." );
        ClassicHoldBinding = transform( """
            Hold to draw until you release. Tap to toggle drawing requires the Lua configuration. The optional bind draws one stroke.
            If you let go while the screen is locked, Hyprland drops the release. If drawing stays on after you unlock, press Escape.
            """ );
        OptionalDrawingBindings = transform( "Optional keys for hold-only drawing and one stroke." );
        GuardedChordInstructions = transform( """
            Without Scroll Lock, replace the Scroll Lock block above with this guarded chord. An ordinary chord loses its release when a
            modifier changes during the hold. If a release is ever lost, the helper stays armed: the next SUPER + ALT + H only re-arms it
            and draws nothing, and a configuration reload resets it.
            """ );

        GuardedChordLuaOnly = transform(
            "The guarded chord for keyboards without Scroll Lock needs the Lua configuration: wayscriber --print-binds hyprland-lua" );

        FileChoosers = new Images.EnglishFileChooserText( transform );
        var captions = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [SharpMarker.Config.ToggleShortcut.Id] = "Show or hide overlay",
            [ProtocolNames.TogglePassthrough] = "Passthrough on or off",
            [ProtocolNames.DrawHold] = "Draw while held, in passthrough",
            [ProtocolNames.DrawToggle] = "Tap to toggle drawing, or hold to draw, in passthrough",
            [ProtocolNames.DrawStroke] = "Draw one stroke, in passthrough"
        };
        Shortcuts = captions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    public override IReadOnlyDictionary<string, string> Shortcuts { get; }

    public override string PortalBindingSetup { get; }

    public override string PortalTakesNoName { get; }

    public override string TapOrHoldBinding { get; }

    public override string ClassicHoldBinding { get; }

    public override string OptionalDrawingBindings { get; }

    public override string GuardedChordInstructions { get; }

    public override string GuardedChordLuaOnly { get; }

    public override Images.FileChooserText FileChoosers { get; }

    public override string StartupFailureTitle { get; }
}
