using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App;

/// <summary>
/// A collaborator <see cref="ActiveApplication"/> hands effects, results and its owner steps to, in the order it lists its participants.
/// Every effect and result type belongs to one participant, so that order decides only the work after each step. Hiding the overlay and
/// shutting down call each collaborator by name, because their steps interleave with the overlay's own.
/// </summary>
internal interface IOwnerParticipant
{
    /// <summary>Runs an effect this participant owns; false leaves it to the next.</summary>
    bool TryHandle( Effect effect ) => false;

    /// <summary>
    /// Takes a worker's answer this participant owns. The owner asks the overlay for no frame after an answer, so an answer that changes what
    /// shows asks for one itself.
    /// </summary>
    bool TryAnswer( OwnerResult result ) => false;

    /// <summary>Takes a result this participant owns; the owner asks the overlay for a frame after it.</summary>
    bool TryHandle( OwnerResult result ) => false;

    /// <summary>How long the owner may wait before this participant has work again; null when nothing falls due.</summary>
    TimeSpan? NextDelay( ) => null;

    /// <summary>What this participant does after each owner step, once the overlay's show or hide has been applied.</summary>
    void AfterStep( )
    {
    }
}
