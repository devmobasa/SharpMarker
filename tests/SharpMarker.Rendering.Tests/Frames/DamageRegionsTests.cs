using SharpMarker.Domain;
using SharpMarker.Rendering;

namespace SharpMarker.Rendering.Tests;

public sealed class DamageRegionsTests
{
    [Fact]
    public void ClampingInflatedChromeToAFullTargetDoesNotDoubleCountItsPixels( )
    {
        var full = new Rect2( 0, 0, 1024, 1024 );
        var damage = new DamageRegions( );
        damage.Add( full );
        damage.Add( new Rect2( -4, 996, 1028, 1028 ) );
        damage.Clamp( full );
        Assert.Equal( 1024 * 1024, damage.Area );
        Assert.Equal( full, Assert.Single( damage.ToImmutable( ) ) );
    }
}
