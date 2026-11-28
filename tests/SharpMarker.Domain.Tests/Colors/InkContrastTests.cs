using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

/// <summary>Readable ink by OKLab lightness difference, Make readable, and balanced palettes.</summary>
public sealed class InkContrastTests
{
    [Theory]
    [InlineData( 255, 214, 10, true )]
    [InlineData( 255, 255, 255, true )]
    [InlineData( 0, 255, 0, true )]
    [InlineData( 255, 64, 64, false )]
    [InlineData( 64, 156, 255, false )]
    [InlineData( 67, 217, 81, false )]
    [InlineData( 255, 149, 0, false )]
    [InlineData( 0, 0, 0, false )]
    public void InkOnTheWhiteboard( byte red, byte green, byte blue, bool hard )
    {
        Assert.Equal( hard, InkContrast.IsHardToSee( new( red, green, blue ), BoardColors.Whiteboard ) );
    }

    [Theory]
    [InlineData( 0, 0, 0, true )]
    [InlineData( 0, 0, 128, true )]
    [InlineData( 60, 60, 60, true )]
    [InlineData( 255, 64, 64, false )]
    [InlineData( 0, 0, 255, false )]
    [InlineData( 255, 255, 255, false )]
    public void InkOnTheBlackboard( byte red, byte green, byte blue, bool hard )
    {
        Assert.Equal( hard, InkContrast.IsHardToSee( new( red, green, blue ), BoardColors.Blackboard ) );
    }

    [Fact]
    public void AlphaDoesNotMakeInkReadable( )
    {
        Assert.Equal( InkContrast.IsHardToSee( new( 255, 214, 10 ), BoardColors.Whiteboard ),
            InkContrast.IsHardToSee( new( 255, 214, 10, 40 ), BoardColors.Whiteboard ) );
    }

    [Theory]
    [InlineData( 255, 214, 10, 248, 249, 252 )]
    [InlineData( 0, 255, 0, 248, 249, 252 )]
    [InlineData( 0, 0, 128, 12, 13, 16 )]
    [InlineData( 60, 60, 60, 12, 13, 16 )]
    [InlineData( 200, 200, 255, 250, 245, 232 )]
    public void MakeReadableChangesOnlyLightnessUntilTheInkReads( byte red, byte green, byte blue, byte boardRed, byte boardGreen, byte boardBlue )
    {
        var board = new Rgba( boardRed, boardGreen, boardBlue );
        var ink = Oklch.FromRgba( new( red, green, blue ) );

        var readable = InkContrast.Readable( ink, board );

        Assert.Equal( ink.Hue, readable.Hue );
        Assert.Equal( ink.Chroma, readable.Chroma );
        Assert.NotEqual( ink.Lightness, readable.Lightness );
        Assert.False( InkContrast.IsHardToSee( readable.ToRgba( ), board ) );
        Assert.True( readable
            .InGamut( )
            .IsInGamut );
    }

    [Fact]
    public void ReadableInkIsLeftAsItIs( )
    {
        var red = Oklch.FromRgba( new( 255, 64, 64 ) );

        Assert.Equal( red, InkContrast.Readable( red, BoardColors.Whiteboard ) );
    }

    [Fact]
    public void YellowDarkensOnLightBoardsAndNavyLightensOnDarkOnes( )
    {
        var yellow = Oklch.FromRgba( new( 255, 214, 10 ) );
        var navy = Oklch.FromRgba( new( 0, 0, 128 ) );

        Assert.True( InkContrast.Readable( yellow, BoardColors.Whiteboard ).Lightness < yellow.Lightness );
        Assert.True( InkContrast.Readable( navy, BoardColors.Blackboard ).Lightness > navy.Lightness );
    }

    [Theory]
    [InlineData( 6, BoardTone.Light )]
    [InlineData( 8, BoardTone.Dark )]
    [InlineData( 12, BoardTone.Both )]
    public void ABalancedPaletteHasEvenHuesAtOneLightnessThatReadOnItsBoards( int count, BoardTone tone )
    {
        var palette = BalancedPalette.Create( count, tone );

        Assert.Equal( count, palette.Length );
        Assert.Equal( count, palette
            .Distinct( )
            .Count( ) );

        foreach ( var color in palette )
        {
            Assert.Equal( BalancedPalette.Lightness( tone ), Oklch.FromRgba( color ).Lightness, 2 );
            Assert.Equal( tone == BoardTone.Dark, InkContrast.IsHardToSee( color, BoardColors.Whiteboard ) );
            Assert.False( tone != BoardTone.Light && InkContrast.IsHardToSee( color, BoardColors.Blackboard ) );
        }

        var hues = palette
            .Select( color => Oklch.FromRgba( color ).Hue )
            .ToArray( );

        Assert.InRange( hues[0], BalancedPalette.FirstHue - 1, BalancedPalette.FirstHue + 1 );
        Assert.InRange( Oklch.NormalizedHue( hues[1] - hues[0] ), Oklch.FullTurnDegrees / count - 1, Oklch.FullTurnDegrees / count + 1 );
    }

    [Fact]
    public void ACountOutsideTheRangeIsBroughtIntoIt( )
    {
        Assert.Equal( BalancedPalette.MinimumCount, BalancedPalette.Create( 2, BoardTone.Both ).Length );
        Assert.Equal( BalancedPalette.MaximumCount, BalancedPalette.Create( 40, BoardTone.Both ).Length );
    }
}
