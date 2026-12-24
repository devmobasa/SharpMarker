using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// Floating chrome that slides aside from a contact under way: the toolbar, the status line, the zoom pill, the input HUD, the tour card,
/// the shortcut tip and a notice's toast. It says where it rests, and is told where it is drawn and hit from there: the router hands it input
/// where it rests, and its display nodes are drawn shifted, so it is hit where it shows.
/// </summary>
internal interface IDodging : ISurface
{
    /// <summary>Where the chrome rests now, or none while it shows nothing.</summary>
    Rect2? Resting { get; }

    /// <summary>The current drawn obstacles the surface must not slide over.</summary>
    IReadOnlyList<Rect2> Avoid => [];

    /// <summary>The chrome is now drawn and hit <paramref name="shift"/> from where it rests.</summary>
    void Dodged( Vector2 shift );
}
