namespace SharpMarker.Configurator;

public abstract partial class EditorText
{
    public abstract string EmptyFilenameTemplate { get; }

    public abstract string ExampleBoard { get; }

    public abstract string ExamplePage { get; }

    public abstract string SavesAs( string path );

    public abstract string UnknownPlaceholder( string token );

    /// <summary>A number setting's description followed by the range its box takes.</summary>
    public abstract string DescriptionWithRange( string description, string range );

    /// <summary>A number setting's description followed by the least its box takes, when nothing but the number's type limits it above.</summary>
    public abstract string DescriptionWithMinimum( string description, string minimum );

    /// <summary>Below a box that must hold something: what the configuration uses while it is empty.</summary>
    public abstract string EmptyTextProblem( string fallback );

    public abstract string OcrLanguagesProblem( string fallback );

    public abstract string LabelTemplateProblem { get; }

    public abstract string NumberProblem { get; }
}
