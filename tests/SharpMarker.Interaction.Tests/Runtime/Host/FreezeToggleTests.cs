using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FreezeToggleTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );
}
