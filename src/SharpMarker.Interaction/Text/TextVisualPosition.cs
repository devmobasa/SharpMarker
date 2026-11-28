using SharpMarker.Domain;

namespace SharpMarker.Interaction.Text;

/// <summary>A line and the side of its logical boundary; both are one optional geometry hint.</summary>
internal readonly record struct TextCaretHint( int Line, bool Alternative );

internal readonly record struct TextNavigationPosition( int Line, CaretStop Stop, bool Alternative );
