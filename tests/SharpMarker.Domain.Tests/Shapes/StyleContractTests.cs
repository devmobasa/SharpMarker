using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

public sealed class StyleContractTests
{
    [Fact]
    public void ToolDefaultsUseNamedColorsAndHighlighterHasIndependentOpacity( )
    {
        var settings = ToolSettings.Create( );
        Assert.Equal( Tool.Pen, settings.CurrentTool );
        Assert.Equal( 6, settings.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( new Rgba( 255, 64, 64 ), settings.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Null( settings.StyleFor( Tool.Rectangle )
            .Fill );

        Assert.Equal( 1, settings.StyleFor( Tool.Pen )
            .Opacity );

        Assert.Equal( 0.35f, settings.StyleFor( Tool.Highlighter )
            .Opacity );

        Assert.Equal( 0, settings.SmoothingPasses );
        Assert.Equal( "Sans", settings.Text.Family );
        Assert.Equal( 20, settings.Text.Size );
        var changed = settings.WithStyle( Tool.Pen, settings.StyleFor( Tool.Pen ) with { Width = 12 } );
        Assert.Equal( 12, changed.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( 16, changed.StyleFor( Tool.Highlighter )
            .Width );

        Assert.Equal( 6, settings.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( new Rgba( 255, 230, 70 ), settings.StyleFor( Tool.Highlighter )
            .Stroke );
    }

    [Fact]
    public void ConfiguredThicknessBoundsClampInitialAndUpdatedDefaults( )
    {
        var settings = ToolSettings.Create( thickness: 100, minThickness: 2, maxThickness: 40 );
        Assert.Equal( 40, settings.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( 2, settings
            .WithStyle( Tool.Line, settings.StyleFor( Tool.Line ) with { Width = 0 } )
            .StyleFor( Tool.Line )
            .Width );

        Assert.Throws<ArgumentOutOfRangeException>( ( ) => ToolSettings.Create( minThickness: 50, maxThickness: 40 ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new Style( new Rgba( ), float.NaN, null, 1, LineCap.Round, LineJoin.Round ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => settings.StyleFor( Tool.Pen ) with { Opacity = -1 } );
    }
}
