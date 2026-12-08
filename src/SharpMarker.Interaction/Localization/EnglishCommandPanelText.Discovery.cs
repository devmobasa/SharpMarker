using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText : CommandPanelText
{

    private Func<string, string> _discoveryTransform = static value => value;

    public override string ProfileCaption( SharpMarker.Config.ColorProfile profile ) => _discoveryTransform( profile switch
    {
        SharpMarker.Config.ColorProfile.Print => "Print",
        SharpMarker.Config.ColorProfile.HighContrast => "High contrast",
        _ => "Normal"
    } );

    public override string Suggested => _discoveryTransform( "Suggested" );

    public override string AllCommands => _discoveryTransform( "All commands" );


    public override string ShortcutChip( string key, bool yours ) => key + " · " + _discoveryTransform( yours ? "Yours" : "Default" );

    public override string SavedTime( DateTimeOffset saved ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Saved {0:HH:mm}" ), saved.ToLocalTime( ) );

    public override string VersionAvailable( string version ) =>
        string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Version {0} available" ), version );

    public override string UpToDate( int hours ) => string.Format( CultureInfo.InvariantCulture, _discoveryTransform( "Up to date · {0} h ago" ), hours );
}
