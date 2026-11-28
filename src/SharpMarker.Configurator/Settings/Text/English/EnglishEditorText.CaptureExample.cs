namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText : EditorText
{
    public override string EmptyFilenameTemplate => _changesTransform( "Enter a file-name template to see an example." );

    public override string ExampleBoard => _changesTransform( "Whiteboard" );

    public override string ExamplePage => "p2";

    public override string SavesAs( string path ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "Saves as {0}" ), path );

    public override string UnknownPlaceholder( string token ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "Unknown file-name placeholder: {0}" ), token );
}
