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

    public override string DescriptionWithRange( string description, string range ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "{0} Range {1}." ), description, range );

    public override string DescriptionWithMinimum( string description, string minimum ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "{0} At least {1}." ), description, minimum );

    public override string EmptyTextProblem( string fallback ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _changesTransform( "This cannot be empty. {0} is used instead." ), fallback );

    public override string OcrLanguagesProblem( string fallback ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
        _changesTransform( "Join language codes with +, such as eng+deu. Until they are valid, {0} is used." ), fallback );

    public override string LabelTemplateProblem => _changesTransform(
        "Use only the placeholders above, {{ or }} for a brace, and at most 1024 characters. Until the label is valid, the default label is used." );

    public override string NumberProblem => _changesTransform( "Enter a number, such as 14 or 14.5. The last valid number stays in use." );
}
