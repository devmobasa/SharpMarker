using System.Globalization;
namespace SharpMarker.Interaction.Localization;

public abstract partial class CommandPanelText
{

    public abstract string ProfileCaption( SharpMarker.Config.ColorProfile profile );

    public abstract string Suggested { get; }

    public abstract string AllCommands { get; }


    public abstract string ShortcutChip( string key, bool yours );

    public abstract string SavedTime( DateTimeOffset saved );

    public abstract string VersionAvailable( string version );

    public abstract string UpToDate( int hours );
}
