using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

/// <summary>The commands that throw work away and are painted in the danger colour; the palette never suggests one.</summary>
internal static class DestructiveCommands
{
    internal static bool Includes( string? name ) => name == CommandNames.ClearCanvas;
}
