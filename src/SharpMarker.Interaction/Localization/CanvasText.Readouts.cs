namespace SharpMarker.Interaction.Localization;

public abstract partial class CanvasText
{
    public abstract string Circle { get; }

    public abstract string Ellipse { get; }

    public abstract string Line { get; }

    public abstract string Rectangle { get; }

    public abstract string Triangle { get; }

    public abstract string Recognized( string name, string key );
}

public sealed partial class EnglishCanvasText
{
    public override string Circle { get; }

    public override string Ellipse { get; }

    public override string Line { get; }

    public override string Rectangle { get; }

    public override string Triangle { get; }

    private readonly string _recognizedWithKey;

    private readonly string _recognizedUndo;

    public override string Recognized( string name, string key ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         key.Length > 0 ? _recognizedWithKey : _recognizedUndo, name, key );
}
