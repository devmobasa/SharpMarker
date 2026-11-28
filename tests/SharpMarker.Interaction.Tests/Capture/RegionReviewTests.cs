using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RegionReviewTests
{
    private static readonly AssetId Frozen = new( new string( 'a', 64 ) );
}
