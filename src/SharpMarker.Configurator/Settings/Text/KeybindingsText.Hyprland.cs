namespace SharpMarker.Configurator;

/// <summary>Text for the shortcuts Hyprland takes before the overlay sees them.</summary>
public abstract partial class KeybindingsText
{
    public abstract string HyprlandFilter { get; }

    public abstract string NoneTakenByHyprland { get; }

    public abstract string RefreshHyprland { get; }

    public abstract string RefreshHyprlandTip { get; }

    public abstract string HyprlandUnreadable { get; }

    public abstract string KeepAnyway { get; }

    public abstract string KeepAnywayTip { get; }

    /// <summary>The badge on a row, naming what the Hyprland bind does.</summary>
    public abstract string HyprlandBadge( string action );

    /// <summary>A shortcut a Hyprland bind takes first, for the badge's tooltip and accessible name.</summary>
    public abstract string HyprlandTaken( string chord, string action );

    /// <summary>A shortcut a Hyprland bind that runs Wayscriber takes, which is the person's own binding.</summary>
    public abstract string HyprlandYours( string chord, string action );

    /// <summary>The bind's dispatcher and argument as Hyprland runs them.</summary>
    public abstract string HyprlandRuns( string command );

    /// <summary>The warning when a recorded or typed chord is one Hyprland takes first.</summary>
    public abstract string HyprlandWarning( string chord, string action );

    /// <summary>Under "Find by shortcut", what pressing the chord does: a Hyprland bind runs before any overlay command.</summary>
    public abstract string HyprlandFindTaken( string chord );

    public abstract string HyprlandFindYours( string chord );
}
