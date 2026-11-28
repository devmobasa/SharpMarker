using Avalonia.Styling;

namespace Tessera;

/// <summary>
/// The design system for one appearance: its tokens, a brush per colour role, and the control themes and components built from
/// them. Controls keep Avalonia's behaviour, focus and automation; the kit only decides how they look. Make one kit per appearance
/// and reuse it, since every theme and brush is made once.
/// </summary>
public sealed partial class TesseraKit
{
    public TesseraKit( TesseraTokens tokens )
    {
        ArgumentNullException.ThrowIfNull( tokens );

        Tokens = tokens;
        Brushes = new TesseraBrushes( tokens.Palette );

        PrimaryButton = ButtonTheme( PrimaryLook( ) );
        SecondaryButton = ButtonTheme( SecondaryLook( ) );
        GhostButton = ButtonTheme( GhostLook( ) );
        DestructiveButton = ButtonTheme( DestructiveLook( ) );
        Segment = SegmentTheme( );
        Switch = SwitchTheme( );
        NavigationItem = NavigationItemTheme( nested: false );
        NestedNavigationItem = NavigationItemTheme( nested: true );
        NavigationHeading = NavigationHeadingTheme( );
    }

    public TesseraTokens Tokens { get; }

    public TesseraBrushes Brushes { get; }

    public TesseraPalette Palette => Tokens.Palette;

    public TesseraTypography Type => Tokens.Type;

    public TesseraMetrics Metrics => Tokens.Metrics;

    public TesseraMotion Motion => Tokens.Motion;

    /// <summary>A filled accent button for a window's or form's main action. Use one per surface.</summary>
    public ControlTheme PrimaryButton { get; }

    /// <summary>A neutral raised button for every other action.</summary>
    public ControlTheme SecondaryButton { get; }

    /// <summary>A borderless button that shows its surface only under the pointer, pressed or with keyboard focus: icon and toolbar buttons.</summary>
    public ControlTheme GhostButton { get; }

    /// <summary>A filled danger button for an action that cannot be undone.</summary>
    public ControlTheme DestructiveButton { get; }

    /// <summary>One <see cref="Avalonia.Controls.Primitives.ToggleButton"/> of a <see cref="SegmentedControl"/>.</summary>
    public ControlTheme Segment { get; }

    /// <summary>A Boolean drawn as an on/off switch. It stays a <see cref="Avalonia.Controls.CheckBox"/>, so it reads and toggles like one.</summary>
    public ControlTheme Switch { get; }

    /// <summary>One entry of a navigation list: quiet text that brightens on hover, with an accent bar and tint when selected.</summary>
    public ControlTheme NavigationItem { get; }

    /// <summary>
    /// An entry under a <see cref="NavigationHeading"/>: indented, on a guide line that joins the group's entries, with the selection
    /// marker on that line.
    /// </summary>
    public ControlTheme NestedNavigationItem { get; }

    /// <summary>A group's title in a navigation list, above its nested entries. It never takes focus, a click or the selection.</summary>
    public ControlTheme NavigationHeading { get; }
}
