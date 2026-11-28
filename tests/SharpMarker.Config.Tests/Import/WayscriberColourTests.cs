namespace SharpMarker.Config.Tests;

public sealed class WayscriberColourTests
{
    [Theory]
    [InlineData( "红色", "red", "#f5333f" )]
    [InlineData( "绿色", "green", "#2ec27e" )]
    [InlineData( "蓝色", "blue", "#3584e4" )]
    [InlineData( "黄色", "yellow", "#f6d32d" )]
    [InlineData( "橙色", "orange", "#ff7800" )]
    [InlineData( "粉色", "pink", "#c061cb" )]
    [InlineData( "白色", "white", "#ffffff" )]
    [InlineData( "黑色", "black", "#241f31" )]
    public void TranslatedNamesMapAtEveryNamedColourReader( string translated, string name, string hex )
    {
        var source = $"[drawing]\ndefault_color='{translated}'\n[laser]\ncolor='{translated}'\n" +
                     $"[ui.click_highlight]\nfill_color='{translated}'";
        var result = WayscriberSettings.Read( source, new( ) );

        Assert.Equal( name, result.Config.Drawing.DefaultColor );
        Assert.Equal( hex, result.Config.Overlay.LaserColor );
        Assert.Equal( hex, result.Config.ClickHighlight.FillColor );
        Assert.Equal( 3, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Mapped ) );
    }
}
