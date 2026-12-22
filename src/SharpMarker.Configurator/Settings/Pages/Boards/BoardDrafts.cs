using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>What a language switch carries from the Boards page built in the old words to the one built in the new.</summary>
internal sealed record BoardDraftState( int NextNumber, ImmutableArray<BoardCardDraft> Cards, string? SelectedId );

internal sealed record BoardCardDraft( string SavedId, int Index, int Number, BoardTemplateConfig Value, string? Flagged, BoardCardProblem? Problem );

/// <summary>The validation kind or the conflicting id, captured when the warning was shown.</summary>
internal sealed record BoardCardProblem( BoardTemplateProblem? Kind, string? DuplicateId = null )
{
    internal string? In( BoardsEditorText text ) => this switch
    {
        { Kind: { } kind } => text.Problems[kind],
        { DuplicateId: { } id } => text.DuplicateId( id ),
        _ => null
    };
}
