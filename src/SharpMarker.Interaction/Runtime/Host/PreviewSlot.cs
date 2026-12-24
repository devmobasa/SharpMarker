using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The one preview shown over the document, and who holds it: a canvas gesture, the text being typed, a selection's style edit or an image
/// crop. The slot is free or held by one owner. A set by an owner that does not hold the slot is refused and a release by one is ignored;
/// neither throws. A canvas gesture alone takes the slot from whoever holds it, since a drag with a button other than the left one can start
/// over the text being typed and must show what it draws; the text shows again at its next change once the drag has let the slot go. A scene
/// committed through <c>DocumentPublisher.CommitScene</c> revokes the slot, whoever holds it, since each preview was built over the scene it
/// replaces; its owner previews again at its next change.
/// Any other publication leaves the slot: it ends the canvas edit and the selection's style preview built on the page it replaced, and a
/// preview kept across it finds its shapes when it is painted. A palette step's preview is shown over the slot without taking it.
/// </summary>
internal sealed class PreviewSlot
{
    private object? _holder;

    internal ScenePreview? Current { get; private set; }

    private bool IsHeldBy( object owner ) => ReferenceEquals( _holder, owner );

    /// <summary>Shows the owner's preview while the slot is free or already the owner's; false, and nothing changed, while another holds it.</summary>
    internal bool Set( object owner, ScenePreview preview )
    {
        if ( _holder is not null && !IsHeldBy( owner ) )
        {
            return false;
        }

        Take( owner, preview );

        return true;
    }

    /// <summary>Shows the owner's preview whoever held the slot, as a canvas gesture's start does.</summary>
    internal void Take( object owner, ScenePreview preview )
    {
        _holder = owner;
        Current = preview;
    }

    /// <summary>Ends the owner's preview; a release by an owner that does not hold the slot leaves the holder's preview in place.</summary>
    internal void Release( object owner )
    {
        if ( IsHeldBy( owner ) )
        {
            Revoke( );
        }
    }

    /// <summary>Ends the preview whoever holds it, as a publication does.</summary>
    internal void Revoke( )
    {
        _holder = null;
        Current = null;
    }
}
