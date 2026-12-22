namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>A single-line text field with its caret, selection and composition, or its placeholder while it is empty.</summary>
public sealed record InlineTextFieldVisual( string Text, string Preedit, int Caret, int Anchor, string Placeholder, bool Error, bool Focused )
{
    public const float FontSize = 13;

    public const float Padding = 8;

    public const float CaretRoom = 2;

    public int PreeditCaret { get; init; }

    public bool CaretAlternative { get; init; }

    /// <summary>The field stands on the palette's search plate, so it draws no box of its own.</summary>
    public bool OnSearchPlate { get; init; }

    /// <summary>The text with the composition in place of the selection.</summary>
    public string Composed => Compose( Text, Preedit, Caret, Anchor );

    /// <summary>The field inside a sentence that <paramref name="caption"/> makes around its text, with the caret and the selection moved along.</summary>
    internal InlineTextFieldVisual Within( Func<string, string> caption )
    {
        var parts = caption( TextMark ).Split( TextMark, 2 );
        var before = parts[0];

        return this with { Text = before + Text + parts[1], Caret = before.Length + Caret, Anchor = before.Length + Anchor };
    }

    /// <summary>Stands for the field's text while the sentence is split around it; no catalogue holds this character.</summary>
    private const string TextMark = "\uFFFC";

    internal static string Compose( string text, string preedit, int caret, int anchor )
    {
        if ( preedit.Length == 0 )
        {
            return text;
        }

        return text[..Math.Min( caret, anchor )] + preedit + text[Math.Max( caret, anchor )..];
    }
}
