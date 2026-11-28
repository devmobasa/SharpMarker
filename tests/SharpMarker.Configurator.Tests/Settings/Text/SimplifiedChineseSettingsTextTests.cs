namespace SharpMarker.Configurator.Tests;

/// <summary>Chinese metadata has the complete English identity set and no accidental English fallback.</summary>
public sealed class SimplifiedChineseSettingsTextTests
{
    [Fact]
    public void SettingsTablesCoverEveryEnglishKeyAndTranslateEveryDisplayValue( )
    {
        var english = new EnglishSettingsText( );
        var chinese = new SimplifiedChineseSettingsText( );
        AssertTable( english.CaptionEntries, chinese.CaptionEntries );
        AssertTable( english.GroupEntries, chinese.GroupEntries );
        AssertKeys( english.SectionEntries, chinese.SectionEntries );
        AssertKeys( english.SettingEntries, chinese.SettingEntries );
        foreach ( var (key, source) in english.SectionEntries )
        {
            Different( source.Title, chinese.SectionEntries[key].Title );
            Different( source.Description, chinese.SectionEntries[key].Description );
        }

        foreach ( var (key, source) in english.SettingEntries )
        {
            var target = chinese.SettingEntries[key];
            Different( source.Description, target.Description );
            AssertLabel( source.Label, target.Label );
            AssertUnit( source.Unit, target.Unit );
            AssertLabel( source.Note, target.Note );
        }

        Different( english.BackgroundNote, chinese.BackgroundNote );
        Different( english.AttachedServiceRemoval, chinese.AttachedServiceRemoval );
        Assert.Equal( "extension.key", chinese.Caption( "extension.key" ) );
        Assert.Equal( "extension.section", chinese.Title( "extension.section" ) );
        Assert.Equal( "", chinese.Description( "extension.section" ) );
        Assert.Equal( new SettingText( "" ), chinese.Setting( "extension", "key" ) );
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"Settings: {chinese.CaptionEntries.Count} captions, {chinese.SectionEntries.Count} sections, " +
            $"{chinese.SettingEntries.Count} settings, {chinese.GroupEntries.Count} groups, 4 text properties." );
    }

    [Fact]
    public void ChoiceTablesKeepTheirIdsAndTranslateCaptionsIncludingNamedColors( )
    {
        var english = new EnglishChoiceText( );
        var chinese = new SimplifiedChineseChoiceText( );
        AssertKeys( english.Values, chinese.Values );
        AssertKeys( english.Formats, chinese.Formats );
        foreach ( var (key, source) in english.Values )
        {
            // Paper standards, video heights, physical key names and process signal tokens are invariant.
            if ( key is "A4" or "Letter" or "P1080" or "P720" or "P540" or "Alt" or "Ctrl" or "Shift" or "Super" or "Tab" or "SIGUSR1" or "SIGUSR2" )
            {
                Assert.Equal( source, chinese.Values[key] );
            }
            else
            {
                Different( source, chinese.Values[key] );
            }
        }

        // Image format acronyms remain verbatim in this separate display table.
        Assert.Equal( "PNG", chinese.Formats["png"] );
        Assert.Equal( "JPG", chinese.Formats["jpg"] );
        Assert.Equal( "JPEG", chinese.Formats["jpeg"] );
        Assert.Equal( english.Formats, chinese.Formats );
        Assert.Equal( "红色", ChoiceCaptions.Caption( "defaultColor", "red", chinese ) );
        Assert.Equal( "PNG", ChoiceCaptions.Caption( "format", "png", chinese ) );
        Assert.Equal( "custom-value", ChoiceCaptions.Caption( "extension", "custom-value", chinese ) );
        TestContext.Current.TestOutputHelper!.WriteLine( $"Choices: {chinese.Values.Count} values, {chinese.Formats.Count} formats." );
    }

    private static void AssertLabel( string? english, string? chinese )
    {
        if ( english is null )
        {
            Assert.Null( chinese );

            return;
        }

        Different( english, chinese );
    }

    private static void AssertUnit( string? english, string? chinese )
    {
        // Mathematical symbols, percent, the compact PDF point unit and binary size units remain invariant.
        if ( english is null or "×" or "°" or "%" or "pt" or "KiB" or "MiB" )
        {
            Assert.Equal( english, chinese );

            return;
        }

        Different( english, chinese );
        var expected = english switch
        {
            "px" => "像素",
            "ms" => "毫秒",
            "s" => "秒",
            "h" => "小时",
            _ => ""
        };

        Assert.NotEmpty( expected );
        Assert.Equal( expected, chinese );
    }

    private static void AssertTable( IReadOnlyDictionary<string, string> english, IReadOnlyDictionary<string, string> chinese )
    {
        AssertKeys( english, chinese );
        foreach ( var (key, source) in english )
        {
            Different( source, chinese[key] );
        }
    }

    private static void AssertKeys<T>( IReadOnlyDictionary<string, T> english, IReadOnlyDictionary<string, T> chinese ) =>
        Assert.Equal( english.Keys.Order( StringComparer.Ordinal ), chinese.Keys.Order( StringComparer.Ordinal ) );

    private static void Different( string english, string? chinese )
    {
        Assert.False( string.IsNullOrWhiteSpace( chinese ) );
        Assert.NotEqual( english, chinese );
    }
}
