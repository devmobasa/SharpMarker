using System.Globalization;

namespace SharpMarker.Configurator;

public sealed partial class EnglishKeybindingsText : KeybindingsText
{
    private readonly Func<string, string> _transform;

    public override string HyprlandFilter => _transform( "Taken by Hyprland" );

    public override string NoneTakenByHyprland => _transform( "Hyprland takes none of the overlay's shortcuts first." );

    public override string RefreshHyprland => _transform( "Refresh Hyprland binds" );

    public override string RefreshHyprlandTip => _transform( "Read Hyprland's binds again after changing its configuration" );

    public override string HyprlandUnreadable => _transform( "Hyprland's binds could not be read." );

    public override string KeepAnyway => _transform( "Keep anyway" );

    public override string KeepAnywayTip => _transform( "Keep the shortcut; Hyprland still takes it first" );

    public override string HyprlandBadge( string action ) => Format( "Hyprland: {0}", action );

    public override string HyprlandTaken( string chord, string action ) =>
        Format( "Hyprland takes {0} first for {1}; the overlay never receives it.", chord, action );

    public override string HyprlandYours( string chord, string action ) =>
        Format( "Hyprland runs Wayscriber for {0}: {1}. This binding is yours, not a conflict.", chord, action );

    public override string HyprlandRuns( string command ) => Format( "Hyprland runs: {0}", command );

    public override string HyprlandWarning( string chord, string action ) =>
        Format( "Hyprland uses {0} for {1}; the overlay never receives it.", chord, action );

    public override string HyprlandFindTaken( string chord ) =>
        Format( "Hyprland runs this when you press {0}; the overlay commands below never receive it.", chord );

    public override string HyprlandFindYours( string chord ) =>
        Format( "Hyprland runs Wayscriber when you press {0}; this binding is yours.", chord );

    private string Format( string format, params object[] values ) => string.Format( CultureInfo.InvariantCulture, _transform( format ), values );
}
