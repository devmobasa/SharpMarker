using SharpMarker.Domain;

namespace SharpMarker.Interaction.Sessions;

/// <summary>
/// The only durable-session publication path. Invalid document values and page offsets never become active: a session whose document or
/// offsets changed is checked whole the first time, and after that against the session that passed, at the cost of what changed.
/// </summary>
internal sealed class SessionOwner( Session initial, ShapeKindRegistry kinds )
{
    private bool _checked;

    internal Session Current { get; private set; } = initial;

    internal bool Publish( Session candidate )
    {
        var changed = Changes( candidate );
        if ( changed && !Admits( candidate ) )
        {
            return false;
        }

        _checked |= changed;
        Current = candidate;

        return true;
    }

    /// <summary>Whether <paramref name="candidate"/> keeps the rules a published session keeps, without publishing it.</summary>
    internal bool Admits( Session candidate )
    {
        if ( !_checked )
        {
            return DocumentValidator.ValidateSession( candidate, kinds )
                .IsEmpty;
        }

        return !Changes( candidate ) ||
               DocumentValidator.ValidateChange( Current, candidate, kinds )
                   .IsEmpty;
    }

    private bool Changes( Session candidate ) =>
        !ReferenceEquals( Current.Document, candidate.Document ) || !ReferenceEquals( Current.PageOffsets, candidate.PageOffsets );
}
