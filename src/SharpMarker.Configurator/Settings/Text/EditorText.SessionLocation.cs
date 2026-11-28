namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string WindowsSessionLocationHelp { get; }

    public abstract string WindowsSessionLocationUnavailable { get; }

    public abstract string WindowsSessionLocation( string path );
}
