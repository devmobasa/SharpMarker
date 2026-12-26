using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed partial class FreezeToggleTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );
}
