using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The palette shows as many rows as its setting says, or fewer when its results are few or its size leaves no room. Its search field
/// stays where it is meanwhile, so that typing never moves the line being typed in.
/// </summary>
public sealed class PaletteRowsTests
{
    private const float RowHeight = 32;

    private const float HeaderAndFooter = 64;

    [Theory]
    [InlineData( 6 )]
    [InlineData( 10 )]
    [InlineData( 20 )]
    public void ThePaletteHoldsTheRowsItsSettingAsksFor( int rows )
    {
        var s = Open( rows );

        Assert.Equal( HeaderAndFooter + rows * RowHeight, Panel( s ).Height );
    }

    [Fact]
    public void FewResultsShrinkItFromTheBottomWhileTheTopStaysWhereItWas( )
    {
        var s = Open( 20, scale: 2 );
        var top = Panel( s ).Top;
        var height = Panel( s ).Height;

        s.Text( "undo" );

        Assert.True( Panel( s ).Height < height, "Few results should shrink the palette" );
        Assert.Equal( top, Panel( s ).Top );
    }

    [Fact]
    public void ALargePaletteKeepsItsSizeAndShowsTheWholeRowsThatFit( )
    {
        var output = new Size2( 1920, 1080 );
        var s = Open( 20, scale: 2, output );

        var panel = Panel( s );
        var rows = (panel.Height - HeaderAndFooter * 2) / (RowHeight * 2);

        Assert.Equal( 1120, panel.Width );
        Assert.Equal( MathF.Floor( rows ), rows );
        Assert.True( rows is > 10 and < 20, $"{rows} rows" );
        Assert.True( panel.Bottom <= output.Height, $"{panel} leaves the output" );
    }

    [Fact]
    public void AFractionalSizeLosesNoRowItHasRoomFor( )
    {
        var s = Open( scale: 1.1f, output: new( 1920, 720 ) );

        Assert.Equal( RowCount( Open( ) ), RowCount( s ) );
    }

    [Fact]
    public void TheSizeThatJustFitsTheRowsShowsThemAll( )
    {
        var s = Open( rows: 6, scale: 2.5f, output: new( 1920, 600 ) );

        Assert.Equal( RowCount( Open( rows: 6 ) ), RowCount( s ) );
    }

    [Fact]
    public void FewerRowsLeaveRoomForALargerSize( )
    {
        var s = Open( rows: 6, scale: 2.5f, output: new( 1920, 900 ) );

        Assert.Equal( 1400, Panel( s ).Width );
    }

    [Fact]
    public void AChangedSettingReachesThePaletteThatIsOpen( )
    {
        var s = Open( );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { PaletteRows = 14 } } );

        Assert.Equal( HeaderAndFooter + 14 * RowHeight, Panel( s ).Height );
    }

    private static Scenario Open( int rows = PaletteRowLimits.Default, float scale = PaletteScaleLimits.Default, Size2? output = null ) => Scenario
        .Start( new AppConfig { Overlay = new( ) { AnimatePalette = false, PaletteRows = rows, PaletteScale = scale } }, size: output ?? new( 1920, 1080 ) )
        .Command( CommandNames.OpenCommandPalette );

    private static int RowCount( Scenario s ) => s
        .App.Build( )
        .Count( node => node.Key.Owner == TestNodeNames.PaletteRow );

    private static Rect2 Panel( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.PalettePanel )
        .Bounds;
}
