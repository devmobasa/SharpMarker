using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string General { get; }

    public abstract string GroupSection( string group, string section );

    public abstract string GroupExpanded( string group );

    public abstract string GroupCollapsed( string group );

    public abstract string ChangedValue( string label, string value );

    public abstract string Changed { get; }

    public abstract string EverythingDefault { get; }

    public abstract string ChangedSection( string title, int count );

    public abstract string ChangedShortcuts( int count );
}
