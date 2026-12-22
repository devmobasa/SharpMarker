namespace SharpMarker.Configurator;

/// <summary>A board to start on, by its id, and the name it is listed and found by as it is typed; no id for the default mode's board.</summary>
internal sealed record BoardStartChoice( string? Id, string Label )
{
    public override string ToString( ) => Label;
}

/// <summary>A paper by its id, listed and found as it is typed by its caption, such as "Isometric dots".</summary>
internal sealed record BoardPaperChoice( string Id, string Label )
{
    /// <summary>A paper by its caption, or by its id when this version has no caption for it.</summary>
    internal static BoardPaperChoice Of( string paper, BoardsEditorText text ) => new( paper, text.Papers.GetValueOrDefault( paper, paper ) );

    public override string ToString( ) => Label;
}
