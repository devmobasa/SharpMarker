namespace SharpMarker.Configurator;

public sealed partial class EnglishKeybindingsText : KeybindingsText
{
    public override string ResetAllMenu => _transform( "Reset all keybindings…" );

    public override string More => _transform( "More keybinding actions" );

    public override string CopyConfigPath => _transform( "Copy config file path" );

    public override string CopyChangedJson => _transform( "Copy changed shortcuts as JSON" );

    public override string CopyLuaBind => _transform( "Copy Hyprland bind (Lua)" );

    public override string CopyConfBind => _transform( "Copy Hyprland bind (hyprland.conf)" );

    public override string BindNeedsValue => _transform( "Compositor binds can't run commands that need a value" );

    public override string SuperAdded => _transform(
        "Adds Super to the first shortcut so a global bind keeps application keys available. Edit the suggested key if needed." );

    public override string ChangesFromDefaults( int count )
    {
        if ( count == 0 )
        {
            return _transform( "No changes from defaults" );
        }

        return Format( count == 1 ? "{0} shortcut changed from defaults" : "{0} shortcuts changed from defaults", count );
    }
}
