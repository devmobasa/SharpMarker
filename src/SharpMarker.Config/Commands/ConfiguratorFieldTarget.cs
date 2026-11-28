namespace SharpMarker.Config;

/// <summary>A stable serialized setting identity carried across the companion launch boundary.</summary>
public sealed record ConfiguratorFieldTarget( string Section, string Key )
{
    public static ConfiguratorFieldTarget Language { get; } = new( UiLanguageNames.Section, UiLanguageNames.Language );

    public static ConfiguratorFieldTarget OnboardingHints { get; } = new( ConfiguratorSections.Overlay, ConfiguratorSections.OnboardingHints );

    public static ConfiguratorFieldTarget InputHud { get; } = new( ConfiguratorSections.InputHud, ConfiguratorSections.Enabled );

    public static ConfiguratorFieldTarget ClickHighlight { get; } = new( ConfiguratorSections.ClickHighlight, ConfiguratorSections.Enabled );

    public static ConfiguratorFieldTarget ShapeLimit { get; } = new( ConfiguratorSections.Session, SessionLimitNames.MaxShapesPerPage );

    public static ConfiguratorFieldTarget SessionFileSize { get; } = new( ConfiguratorSections.Session, SessionLimitNames.MaxFileSizeMb );

    public static ConfiguratorFieldTarget ContextMenu { get; } = new( ConfiguratorSections.Overlay, Keys.ContextMenu );

    public static ConfiguratorFieldTarget MonitorSwitching { get; } = new( ConfiguratorSections.Overlay, Keys.MultiMonitor );

    public static ConfiguratorFieldTarget ToolbarEnabled { get; } = new( ConfiguratorSections.Toolbar, ConfiguratorSections.Enabled );

    public static ConfiguratorFieldTarget DaemonEnabled { get; } = new( ConfiguratorSections.Daemon, ConfiguratorSections.Enabled );

    public static ConfiguratorFieldTarget UpdateInterval { get; } = new( ConfiguratorSections.Daemon, Keys.UpdateCheckHours );

    public override string ToString( ) => string.Join( ConfiguratorFieldNames.Separator, Section, Key );

    public static ConfiguratorFieldTarget? Parse( string value )
    {
        var parts = value.Split( ConfiguratorFieldNames.Separator );
        if ( parts.Length != 2 )
        {
            return null;
        }

        if ( !ConfiguratorSettings.HasRow( parts[0], parts[1] ) )
        {
            return null;
        }

        return new( parts[0], parts[1] );
    }

    private static class Keys
    {
        internal const string ContextMenu = "contextMenu";

        internal const string MultiMonitor = "multiMonitor";

        internal const string UpdateCheckHours = "updateCheckHours";
    }
}
