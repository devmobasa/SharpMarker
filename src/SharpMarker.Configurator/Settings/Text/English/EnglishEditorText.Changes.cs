using System.Globalization;

namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText : EditorText
{
    private Func<string, string> _changesTransform = static value => value;

    private string _changed = "";

    private string _everythingDefault = "";

    private string _changedSection = "";

    private string _changedShortcuts = "";

    private string _changedShortcut = "";

    private string _general = "";

    private string _groupSection = "";

    private string _groupExpanded = "";

    private string _groupCollapsed = "";

    public override string General => _general;

    public override string GroupSection( string group, string section ) => string.Format( CultureInfo.InvariantCulture, _groupSection, group, section );

    public override string GroupExpanded( string group ) => string.Format( CultureInfo.InvariantCulture, _groupExpanded, group );

    public override string GroupCollapsed( string group ) => string.Format( CultureInfo.InvariantCulture, _groupCollapsed, group );

    public override string ChangedValue( string label, string value ) => string.Format(
        CultureInfo.InvariantCulture, _changesTransform( "{0}: {1}" ), label, value );

    public override string Changed => _changed;

    public override string EverythingDefault => _everythingDefault;

    private void InitializeChanges( Func<string, string> transform )
    {
        _changesTransform = transform;
        _general = transform( "General" );
        _groupSection = transform( "{0}: {1}" );
        _groupExpanded = transform( "{0}: expanded" );
        _groupCollapsed = transform( "{0}: collapsed" );
        _changed = transform( "Changed" );
        _everythingDefault = transform( "Everything is at its default" );
        _changedSection = transform( "{0}, {1} changed" );
        _changedShortcuts = transform( "{0} shortcuts changed › Keybindings" );
        _changedShortcut = transform( "{0} shortcut changed › Keybindings" );
    }

    public override string ChangedSection( string title, int count ) => string.Format( CultureInfo.InvariantCulture, _changedSection, title, count );

    public override string ChangedShortcuts( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? _changedShortcut : _changedShortcuts, count );
}
