using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The input HUD shows the keys, chords, mouse buttons and wheel turns the overlay receives as chips that fade, and never what is typed into
/// a text field.
/// </summary>
public sealed partial class InputHudTests
{
    /// <summary>How long a chip takes to fade out, as the HUD fades it.</summary>
    private const int FadeMs = 350;
}
