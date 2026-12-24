using System.Collections.Immutable;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>One choice on the radial menu's ring: a tool to choose, or a group whose tools open on the band outside it.</summary>
public sealed record RadialSlice( string Label, string Icon, string? Command, ImmutableArray<RadialSlice> Children )
{
    public bool Opens => !Children.IsDefaultOrEmpty;
}
