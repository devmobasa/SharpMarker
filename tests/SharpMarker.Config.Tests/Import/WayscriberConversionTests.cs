namespace SharpMarker.Config.Tests;

public sealed class WayscriberConversionTests
{
    [Fact]
    public void DefaultFontSizeUsesTheSamePointUnitsAsSavedText( )
    {
        var imported = WayscriberSettings.Read( "[drawing]\ndefault_font_size = 32", new( ) );

        Assert.Equal( 32f * 96 / 72, imported.Config.Drawing.FontSize, 4 );
        Assert.Empty( imported.Entries.Where( entry => entry.Disposition == ImportDisposition.Invalid ) );
    }

    [Fact]
    public void AutosaveHasOneMeaningInEitherKeyOrder( )
    {
        foreach ( var enabled in new[] { true, false } )
        {
            foreach ( var reverse in new[] { false, true } )
            {
                var settings = Ordered( "autosave_interval_ms=10000", "autosave_enabled=" + enabled.ToString( ).ToLowerInvariant( ), reverse );
                var result = WayscriberSettings.Read( "[session]\n" + settings, new( ) );
                var expected = enabled ? 10 : 0;

                Assert.Equal( expected, result.Config.Session.AutosaveSeconds );
                Assert.All( result.Entries, entry => Assert.Equal( expected.ToString( ), entry.Value ) );
            }
        }

    }

    [Fact]
    public void ArrowStyleAndBothHeadSettingsHaveOneMeaningInEitherKeyOrder( )
    {
        foreach ( var style in new[] { "double", "standard", "pointy", "curved" } )
        {
            foreach ( var headAtEnd in new[] { false, true } )
            {
                foreach ( var reverse in new[] { false, true } )
                {
                    var settings = Ordered( "style='" + style + "'", "head_at_end=" + headAtEnd.ToString( ).ToLowerInvariant( ), reverse );
                    var result = WayscriberSettings.Read( "[arrow]\n" + settings, new( ) );
                    var expected = headAtEnd ? DefaultArrowHeads.End : DefaultArrowHeads.Start;
                    if ( style == "double" )
                    {
                        expected = DefaultArrowHeads.Both;
                    }

                    Assert.Equal( expected, result.Config.Drawing.ArrowHeads );
                    Assert.DoesNotContain( result.Entries, entry => entry.Disposition == ImportDisposition.Invalid );
                }
            }
        }

    }

    [Fact]
    public void ExplicitToolbarDisplayWinsOverTheOlderMinimizedFlagInEitherKeyOrder( )
    {
        foreach ( var reverse in new[] { false, true } )
        {
            var settings = Ordered( "top_minimized=true", "top_display_mode='full'", reverse );
            var result = WayscriberSettings.Read( "[ui.toolbar]\n" + settings, new( ) );

            Assert.Equal( ToolbarDisplay.Full, result.Config.Toolbar.Display );
        }

    }

    [Fact]
    public void StepButtonsNeedVisibilityAndEnablementInEitherTableOrder( )
    {
        foreach ( var reverse in new[] { false, true } )
        {
            var source = Ordered( "[history]\ncustom_section_enabled=false", "[ui.toolbar]\nshow_step_section=true", reverse );
            var result = WayscriberSettings.Read( source, new( ) );

            Assert.False( result.Config.Toolbar.StepSection );
        }
    }

    [Fact]
    public void FontWeightsMatchWayscribersNamedAndNumericPangoWeights( )
    {
        (string Source, int Expected)[] weights =
        [
            ("ultralight", 200),
            ("light", 300),
            ("normal", 400),
            ("bold", 700),
            ("ultrabold", 800),
            ("heavy", 900),
            ("750", 800),
            ("700", 700),
            ("Bold", 700)
        ];

        foreach ( var (weight, expected) in weights )
        {
            var result = WayscriberSettings.Read( "[drawing]\nfont_weight='" + weight + "'", new( ) );

            Assert.Equal( expected, result.Config.Drawing.FontWeight );
            Assert.DoesNotContain( result.Entries, entry => entry.Disposition == ImportDisposition.Invalid );
        }
    }

    [Fact]
    public void TotalTomlDepthIncludesDottedKeysHeadersAndInlineTables( )
    {
        var deep = string.Join( '.', Enumerable.Repeat( "a", 2000 ) );
        var prefix = string.Join( '.', Enumerable.Repeat( "a", 20 ) );
        string[] excessive =
        [
            deep + "=1",
            "[" + deep + "]\nx=1",
            "[[" + deep + "]]\nx=1",
            "[" + prefix + "]\n" + prefix + "=1",
            "[" + prefix + "]\nx={" + prefix + "=1}",
            "x={" + prefix + "={" + prefix + "=1}}"
        ];

        foreach ( var source in excessive )
        {
            Assert.Throws<FormatException>( ( ) => WayscriberSettings.Read( source, new( ) ) );
        }

        Assert.Single( WayscriberSettings.Read( "[a.b]\nc={d={e=1}}", new( ) ).Entries );
        Assert.Single( WayscriberSettings.Read( string.Join( '.', Enumerable.Repeat( "a", 32 ) ) + "=1", new( ) ).Entries );
    }

    private static string Ordered( string first, string second, bool reverse ) => reverse ? second + "\n" + first : first + "\n" + second;
}
