using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

public sealed class ValueContractTests
{
    [Fact]
    public void AffineCompositionAppliesLeftTransformBeforeRight( )
    {
        var transform = Affine2
            .Scale( 2, 3 )
            .Then( Affine2.Translation( new Vector2( 10, -4 ) ) );

        Assert.Equal( new Point2( 14, 5 ), transform.Transform( new Point2( 2, 3 ) ) );
        var rotation = Affine2.Rotation( MathF.PI / 2, new Point2( 10, 20 ) );
        AssertPoint( new Point2( 10, 25 ), rotation.Transform( new Point2( 15, 20 ) ) );
        var bounds = rotation.Transform( new Rect2( 10, 20, 15, 22 ) );
        AssertPoint( new Point2( 8, 20 ), new Point2( bounds.Left, bounds.Top ) );
        AssertPoint( new Point2( 10, 25 ), new Point2( bounds.Right, bounds.Bottom ) );
    }

    [Theory]
    [InlineData( 0.25f, 4f, -1f, 2f )]
    [InlineData( -2f, 0.5f, 2f, -3f )]
    [InlineData( 3f, 2f, 0f, 0f )]
    public void AffineInverseRoundTripsTranslationRotationAndScale( float x, float y, float dx, float dy )
    {
        var transform = Affine2
            .Scale( x, y )
            .Then( Affine2.Rotation( 0.7f, new Point2( 4, 8 ) ) )
            .Then( Affine2.Translation( new Vector2( dx, dy ) ) );

        Assert.True( transform.TryInverse( out var inverse ) );
        foreach ( var point in new[] { new Point2( 1, 2 ), new Point2( -20, 30 ), new Point2( 0, 0 ) } )
        {
            AssertPoint( point, inverse.Transform( transform.Transform( point ) ) );
        }

        Assert.False( Affine2
            .Scale( 0, 1 )
            .TryInverse( out _ ) );
    }

    [Fact]
    public void RectanglesPreserveDegenerateEdgesAndRejectOnlyDisjointIntersection( )
    {
        var rect = new Rect2( 5, 10, 20, 30 );
        Assert.True( rect.Contains( new Point2( 20, 30 ) ) );
        Assert.False( rect.Contains( new Point2( 20.01f, 30 ) ) );
        Assert.Equal( new Rect2( 5, 10, 25, 40 ), rect.Union( new Rect2( 20, 30, 25, 40 ) ) );
        Assert.Equal( new Rect2( 20, 30, 20, 30 ), rect.Intersect( new Rect2( 20, 30, 25, 40 ) ) );
        Assert.Null( rect.Intersect( new Rect2( 21, 31, 25, 40 ) ) );
        Assert.Equal( new Rect2( -4, -8, 3, 2 ), Rect2.FromPoints( new Point2( 3, -8 ), new Point2( -4, 2 ) ) );
        Assert.Equal( new Point2( 12.5f, 20 ), rect.Center );
    }

    [Fact]
    public void NonFiniteCoordinatesAndNegativeSizesAreRejected( )
    {
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Point2( float.NaN, 0 ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Vector2( 0, float.PositiveInfinity ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Size2( -1, 0 ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Rect2( 10, 0, 0, 10 ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => Affine2
            .Translation( new Vector2( float.MaxValue, 0 ) )
            .Transform( new Point2( float.MaxValue, 0 ) ) );
    }

    [Theory]
    [InlineData( " #f80 ", 255, 136, 0, 255, "#FF8800" )]
    [InlineData( "123456", 18, 52, 86, 255, "#123456" )]
    [InlineData( "#12345678", 18, 52, 86, 120, "#12345678" )]
    public void HexUsesStraightRgbaAndOpaqueAlphaDefault( string text, int r, int g, int b, int a, string canonical )
    {
        Assert.True( Rgba.TryParseHex( text, out var color ) );
        Assert.Equal( new Rgba( ( byte ) r, ( byte ) g, ( byte ) b, ( byte ) a ), color );
        Assert.Equal( canonical, color.ToHex( ) );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( "#" )]
    [InlineData( "##fff" )]
    [InlineData( "#12" )]
    [InlineData( "#zzzzzz" )]
    [InlineData( "#12345g" )]
    public void MalformedHexIsRefused( string? text ) => Assert.False( Rgba.TryParseHex( text, out _ ) );

    /// <summary>One brightness rule picks every contrasting ink: weighted 299, 587 and 114, light from half white up, alpha aside.</summary>
    [Theory]
    [InlineData( 128, 128, 128, 128_000, true )]
    [InlineData( 127, 127, 127, 127_000, false )]
    [InlineData( 255, 255, 255, 255_000, true )]
    [InlineData( 0, 0, 255, 29_070, false )]
    [InlineData( 255, 214, 10, 203_003, true )]
    public void BrightnessDecidesWhetherAColourIsLight( byte r, byte g, byte b, int brightness, bool light )
    {
        var color = new Rgba( r, g, b, 40 );

        Assert.Equal( brightness, color.Brightness( ) );
        Assert.Equal( light, color.IsLight( ) );
    }

    [Fact]
    public void HsvUsesDegreesWrapsHueClampsChannelsAndPreservesAlpha( )
    {
        Assert.Equal( new Rgba( 0, 255, 0, 80 ), Rgba.FromHsv( 480, 1, 1, 80 ) );
        Assert.Equal( new Rgba( 255, 0, 255, 255 ), Rgba.FromHsv( -60, 2, 2 ) );
        Assert.Equal( (0f, 0f, 0f), new Rgba( 0, 0, 0, 255 ).ToHsv( ) );
        Assert.Equal( (240f, 1f, 1f), new Rgba( 0, 0, 255, 255 ).ToHsv( ) );
        foreach ( var color in new[] { new Rgba( 23, 51, 140, 75 ), new Rgba( 128, 128, 128, 50 ), new Rgba( 255, 1, 0, 0 ) } )
        {
            var (h, s, v) = color.ToHsv( );
            Assert.Equal( color, Rgba.FromHsv( h, s, v, color.A ) );
        }

        Assert.Throws<ArgumentOutOfRangeException>( ( ) => Rgba.FromHsv( float.NaN, 1, 1 ) );
    }

    [Fact]
    public void NewIdentifiersUseVersionSevenAndAssetsRequireCanonicalSha256( )
    {
        var ids = new[]
        {
            ShapeId.New( )
                .Value,
            SceneId.New( )
                .Value,
            GroupId.New( )
                .Value
        };

        Assert.Equal( ids.Length, ids
            .Distinct( )
            .Count( ) );

        Assert.All( ids, id => Assert.Equal( '7', id
            .ToString( "D" )[14] ) );

        Assert.Equal( new string( 'a', 64 ), new AssetId( new string( 'A', 64 ) ).Sha256Hex );
        Assert.Throws<ArgumentException>( ( ) => new AssetId( "../asset" ) );
        Assert.Throws<ArgumentException>( ( ) => new AssetId( new string( 'g', 64 ) ) );
    }

    private static void AssertPoint( Point2 expected, Point2 actual )
    {
        Assert.InRange( MathF.Abs( expected.X - actual.X ), 0, 0.0001f );
        Assert.InRange( MathF.Abs( expected.Y - actual.Y ), 0, 0.0001f );
    }
}
