namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCanvasText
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
