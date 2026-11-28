namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string EmptyFilenameTemplate { get; }

    public abstract string ExampleBoard { get; }

    public abstract string ExamplePage { get; }

    public abstract string SavesAs( string path );

    public abstract string UnknownPlaceholder( string token );
}
