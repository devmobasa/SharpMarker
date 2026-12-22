using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>What the comparison behind the golden pictures reports and what it accepts.</summary>
public sealed class GoldenTilesTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void OneChangedWordIsReported( int scale )
    {
        var worst = WorstAfter( "picker", scale, WithOtherTitle );

        Assert.False( worst.IsAccepted, $"The worst tile differs in {worst.Pixels} pixels." );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void OneMissingIconIsReported( int scale )
    {
        var worst = WorstAfter( "palette", scale, WithoutSearchIcon );

        Assert.False( worst.IsAccepted, $"The worst tile differs in {worst.Pixels} pixels." );
    }

    [Fact]
    public void ScatteredAntialiasingNoiseIsAccepted( )
    {
        // One pixel in every square of 16, so four in each tile and more than a thousand in the picture.
        const int spacing = 16;
        using var expected = Painted( "palette", scale: 1, nodes => nodes );
        using var actual = expected.Copy( );
        for ( var y = spacing / 2; y < actual.Height; y += spacing )
        {
            for ( var x = spacing / 2; x < actual.Width; x += spacing )
            {
                var pixel = actual.GetPixel( x, y );
                actual.SetPixel( x, y, pixel.WithRed( ( byte ) (pixel.Red ^ 0x40) ) );
            }
        }

        var worst = GoldenTiles.Worst( expected, actual );

        Assert.Equal( 4, worst.Pixels );
        Assert.True( worst.IsAccepted );
    }

    [Fact]
    public void TheWorstTileIsNamedByItsCornerAlsoInAPartialTileAtTheEdge( )
    {
        using var expected = new SKBitmap( 70, 40, SKColorType.Rgba8888, SKAlphaType.Premul );
        expected.Erase( SKColors.White );
        using var actual = expected.Copy( );
        actual.SetPixel( 0, 0, SKColors.Black );
        for ( var x = 64; x < 70; x++ )
        {
            actual.SetPixel( x, 39, SKColors.Black );
        }

        Assert.Equal( new TileDifference( 6, 64, 32 ), GoldenTiles.Worst( expected, actual ) );
    }

    private static TileDifference WorstAfter( string model, int scale, Func<ImmutableArray<DisplayNode>, ImmutableArray<DisplayNode>> change )
    {
        using var expected = Painted( model, scale, nodes => nodes );
        using var actual = Painted( model, scale, change );

        return GoldenTiles.Worst( expected, actual );
    }

    private static SKBitmap Painted( string model, int scale, Func<ImmutableArray<DisplayNode>, ImmutableArray<DisplayNode>> change )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var (frame, size) = GoldenTests.Model( model, text );
        var target = new SKBitmap( ( int ) size.Width * scale, ( int ) size.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( target, change( frame ), new( size ), scale );

        return target;
    }

    private static ImmutableArray<DisplayNode> WithOtherTitle( ImmutableArray<DisplayNode> frame )
    {
        var node = frame.Single( node => node.Payload is ColorPickerVisual );
        var picker = ( ColorPickerVisual ) node.Payload;
        Assert.Equal( "Outline · 1 shape", picker.Labels.Title );

        return frame.Replace( node, node with { Payload = picker with { Labels = picker.Labels with { Title = "Outline · 1 shapes" } } } );
    }

    private static ImmutableArray<DisplayNode> WithoutSearchIcon( ImmutableArray<DisplayNode> frame )
    {
        var node = frame.Single( node => node.Payload is WidgetVisual { Kind: WidgetKinds.SearchField, IconKey: not null } );
        var field = ( WidgetVisual ) node.Payload;

        return frame.Replace( node, node with { Payload = field with { IconKey = null } } );
    }
}
