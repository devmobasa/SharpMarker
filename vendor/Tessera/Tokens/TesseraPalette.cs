using Avalonia.Media;

namespace Tessera;

/// <summary>A status role's colours: its text and icons, the tinted fill behind them, and that fill's edge.</summary>
public sealed record StatusColors( Color Foreground, Color Fill, Color Border );

/// <summary>
/// The semantic colours every Tessera control reads. Components name roles, never raw colours, so another palette with the same
/// roles restyles all of them. Surfaces run from <see cref="Sunken"/> below the page to <see cref="Raised"/> above cards.
/// </summary>
public sealed record TesseraPalette
{
    /// <summary>The window behind everything else.</summary>
    public required Color Page { get; init; }

    /// <summary>A shade below the page, for navigation beside the content and for tracks that controls sit in.</summary>
    public required Color Sunken { get; init; }

    /// <summary>Cards and grouped content.</summary>
    public required Color Surface { get; init; }

    /// <summary>Above cards: popups, menus, tooltips, a segmented control's chosen segment and keycaps.</summary>
    public required Color Raised { get; init; }

    /// <summary>The neutral button's face, a step above the card it sits on.</summary>
    public required Color Control { get; init; }

    public required Color ControlHover { get; init; }

    public required Color ControlPressed { get; init; }

    /// <summary>Text fields and choices, a shade below the card they are on.</summary>
    public required Color Input { get; init; }

    public required Color InputHover { get; init; }

    public required Color Text { get; init; }

    /// <summary>Descriptions, secondary labels and resting icons.</summary>
    public required Color TextMuted { get; init; }

    /// <summary>Placeholders, headings above groups and other quiet text.</summary>
    public required Color TextFaint { get; init; }

    /// <summary>Text and icons on an accent or danger fill.</summary>
    public required Color TextOnAccent { get; init; }

    /// <summary>Emphasised text in the accent's hue, readable on surfaces.</summary>
    public required Color TextAccent { get; init; }

    /// <summary>Hairlines between rows of one card.</summary>
    public required Color BorderMuted { get; init; }

    /// <summary>The edges of cards and controls.</summary>
    public required Color Border { get; init; }

    /// <summary>A control's edge under the pointer.</summary>
    public required Color BorderStrong { get; init; }

    public required Color Accent { get; init; }

    public required Color AccentHover { get; init; }

    public required Color AccentPressed { get; init; }

    /// <summary>The keyboard focus ring.</summary>
    public required Color Focus { get; init; }

    /// <summary>Painted over a row or borderless button under the pointer.</summary>
    public required Color Hover { get; init; }

    /// <summary>Painted over a row or borderless button while it is pressed.</summary>
    public required Color Pressed { get; init; }

    /// <summary>The accent at low strength, behind a selected item.</summary>
    public required Color Selected { get; init; }

    /// <summary>Behind selected text in a text field.</summary>
    public required Color TextSelection { get; init; }

    /// <summary>A switch's track when it is off.</summary>
    public required Color Track { get; init; }

    public required Color TrackHover { get; init; }

    /// <summary>A switch's knob.</summary>
    public required Color Knob { get; init; }

    /// <summary>Over the content behind a modal surface.</summary>
    public required Color Scrim { get; init; }

    /// <summary>The fill of a button whose action cannot be undone.</summary>
    public required Color DangerAction { get; init; }

    public required Color DangerActionHover { get; init; }

    public required StatusColors Success { get; init; }

    public required StatusColors Warning { get; init; }

    public required StatusColors Danger { get; init; }

    public required StatusColors Info { get; init; }

    /// <summary>The colours of <paramref name="status"/>.</summary>
    public StatusColors Of( StatusRole status ) => status switch
    {
        StatusRole.Success => Success,
        StatusRole.Warning => Warning,
        StatusRole.Danger => Danger,
        _ => Info
    };
}

/// <summary>What a badge, notice or field message reports.</summary>
public enum StatusRole
{
    Info,
    Success,
    Warning,
    Danger
}
