using CsCheck;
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

    /// <summary>The width and height of the grid that random regions lie on, whose cells are counted one by one.</summary>
    private const int Grid = 40;

    [Fact]
    public void TheAreaCountsAPixelOnceHoweverManyRegionsCoverIt( ) => Gen
        .Select( Gen.Int[0, Grid - 1], Gen.Int[0, Grid - 1], Gen.Int[1, Grid], Gen.Int[1, Grid], ( left, top, width, height ) =>
            new Rect2( left, top, Math.Min( Grid, left + width ), Math.Min( Grid, top + height ) ) )
        .Array[0, 12]
        .Sample( boxes =>
        {
            var damage = new DamageRegions( );
            foreach ( var box in boxes )
            {
                damage.Add( box );
            }

            // Regions side by side may have been joined, so the cells are counted in the regions that are left.
            var regions = damage.ToImmutable( );
            var covered = 0;
            for ( var cell = 0; cell < Grid * Grid; cell++ )
            {
                var (x, y) = (cell % Grid, cell / Grid);
                covered += regions.Any( box => box.Left <= x && box.Right > x && box.Top <= y && box.Bottom > y ) ? 1 : 0;
            }

            Assert.Equal( covered, damage.Area );
        } );

    [Fact]
    public void ManyRegionsOverOneAnotherDoNotRepaintTheWholeOutput( )
    {
        var full = new Rect2( 0, 0, 1000, 1000 );
        var damage = new DamageRegions( );
        damage.Add( new Rect2( 100, 100, 110, 110 ) );

        // Each is a tenth of the output and all lie within a quarter of it, but their areas add up to more than all of it.
        var crossing = Enumerable
            .Range( 0, 15 )
            .Select( index => new Rect2( 100 + index * 10, 100 + index * 10, 416 + index * 10, 416 + index * 10 ) )
            .ToArray( );

        damage.ExpandThrough( crossing, full );

        Assert.InRange( damage.Area, 100_000, 250_000 );
        Assert.DoesNotContain( full, damage.ToImmutable( ) );
    }
}
