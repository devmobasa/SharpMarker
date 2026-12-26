#pragma warning disable CA1416
using System.Diagnostics;
using Wayscriber.Config;
using Wayscriber.Config.Storage;

namespace Wayscriber.Config.Tests;

public sealed class ToolbarHiddenIdLimitTests
{

    [Fact]
    public void ToolbarIdLengthMatchesLegacyRawLength( )
    {
        var padded = "  " + new string( 'x', 80 ) + "  "; // legacy: 84 > 80 -> dropped
        var config = new ToolbarConfig { HiddenItems = [padded] }.Normalize( );
        Assert.Empty( config.HiddenItems );
    }
}
