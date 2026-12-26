using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed partial class RegionReviewTests
{
    private static readonly AssetId Frozen = new( new string( 'a', 64 ) );
}
