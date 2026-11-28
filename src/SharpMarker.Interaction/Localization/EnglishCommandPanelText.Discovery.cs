using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText : CommandPanelText
{
    public override string DefaultShortcutSeparator => _discoveryTransform( " / " );

    private Func<string, string> _discoveryTransform = static value => value;

    public override string ProfileCaption( SharpMarker.Config.ColorProfile profile ) => _discoveryTransform( profile switch
    {
        SharpMarker.Config.ColorProfile.Print => "Print",
        SharpMarker.Config.ColorProfile.HighContrast => "High contrast",
        _ => "Normal"
    } );

    public override string Suggested => _discoveryTransform( "Suggested" );

    public override string AllCommands => _discoveryTransform( "All commands" );

    public override string PaletteActions( bool bindable, bool changed, bool hasKeys, string defaults )
    {
        var parts = new List<string> { _discoveryTransform( "Enter run" ) };
        if ( bindable )
        {
            parts.Add( _discoveryTransform( "Ctrl+E change shortcut" ) );
        }

        if ( bindable && changed )
        {
            parts.Add( string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Ctrl+R reset to {0}" ), defaults ) );
        }

        if ( bindable && hasKeys )
        {
            parts.Add( _discoveryTransform( "Ctrl+Delete remove" ) );
        }

        parts.Add( _discoveryTransform( "Escape close" ) );

        return string.Join( " · ", parts );
    }

    public override string ShortcutChip( string key, bool yours ) => key + " · " + _discoveryTransform( yours ? "Yours" : "Default" );

    public override string SavedTime( DateTimeOffset saved ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Saved {0:HH:mm}" ), saved.ToLocalTime( ) );

    public override string VersionAvailable( string version ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Version {0} available" ), version );

    public override string UpToDate( int hours ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Up to date · {0} h ago" ), hours );
}
