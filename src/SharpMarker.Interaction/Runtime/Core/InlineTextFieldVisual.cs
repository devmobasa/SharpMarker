namespace SharpMarker.Interaction.Runtime.Core;

public sealed record InlineTextFieldVisual( string Text, string Preedit, int Caret, int Anchor, string Placeholder, bool Error, bool Focused )
{
    public const float FontSize = 13;

    public const float Padding = 8;

    public const float CaretRoom = 2;

    public int PreeditCaret { get; init; }

    public bool CaretAlternative { get; init; }
}

