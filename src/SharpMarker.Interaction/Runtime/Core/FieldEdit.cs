using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>What a key or an input method does to a single-line text field.</summary>
internal abstract record FieldEdit
{
    internal sealed record Insert( string Text ) : FieldEdit;

    internal sealed record Move( CaretMove To, bool Extend ) : FieldEdit;

    internal sealed record SelectAll : FieldEdit;

    internal sealed record Delete( bool Backwards, bool Word ) : FieldEdit;

    internal sealed record Clear : FieldEdit;

    internal sealed record Undo( bool Redo ) : FieldEdit;

    /// <summary>An input method shows what it is composing, before any of it is part of the text.</summary>
    internal sealed record Compose( string Text, int Caret, Rect2? CandidateRect ) : FieldEdit;

    internal sealed record Commit( string Text, int DeleteBefore, int DeleteAfter, bool ReplaceSelection ) : FieldEdit;

    internal sealed record DropComposition : FieldEdit;

    /// <summary>A key pressed while an input method composes changes nothing: it belongs to the input method.</summary>
    internal sealed record KeepComposition : FieldEdit;
}

internal enum CaretMove
{
    Previous,

    Next,

    Start,

    End
}
