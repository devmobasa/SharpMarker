using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Every choice box shows a proper caption, while the value written to the file stays the configuration's own.</summary>
public sealed class ChoiceCaptionTests
{
    private static readonly string[] Pages =
    [
        "overlay", "toolbar", "inputHud", "passthrough", "drawing", "tablet", "presets", "boards", "capture", "pdf", "keybindings",
        "session", "daemon", "background", "performance", "logging"
    ];

    [Fact]
    public void ChoiceAreasKeepIdentitiesFormatCaptionsAndUnknownUserNames( )
    {
        var expected = ConfiguratorText.English.Choices.Values.Keys.Order( StringComparer.Ordinal );
        var english = ConfiguratorText.English.Choices;
        var pseudo = new EnglishChoiceText( static value => "[!! " + value + " !!]" );
        Assert.Equal( expected, pseudo.Values.Keys.Order( StringComparer.Ordinal ) );
        Assert.Equal( ["jpeg", "jpg", "png"], english.Formats.Keys.Order( StringComparer.Ordinal ) );
        Assert.Equal( english.Formats.Keys.Order( StringComparer.Ordinal ), pseudo.Formats.Keys.Order( StringComparer.Ordinal ) );
        Assert.Equal( "[!! PNG !!]", ChoiceCaptions.Caption( "format", "png", pseudo ) );
        Assert.Equal( "[!! Off !!]", ChoiceCaptions.Caption( "strokeHalo", "off", pseudo ) );
        Assert.Equal( "My profile", ChoiceCaptions.Caption( "colorProfile", "My profile", pseudo ) );
        Assert.Equal( "Off", ChoiceCaptions.Caption( "strokeHalo", "off", english ) );
    }

    [Theory]
    [InlineData( "strokeHalo", "off", "Off" )]
    [InlineData( "strokeHalo", "on", "On" )]
    [InlineData( "strokeHalo", "auto", "Auto" )]
    [InlineData( "floatingBadgePosition", "BottomRight", "Bottom right" )]
    [InlineData( "fit", "FitViewportToPage", "Fit viewport to page" )]
    [InlineData( "colorProfile", "HighContrast", "High contrast" )]
    [InlineData( "pageSize", "A4", "A4" )]
    [InlineData( "level", "Information", "Information" )]
    [InlineData( "format", "png", "PNG" )]
    [InlineData( "format", "jpeg", "JPEG" )]
    [InlineData( "activationSignal", "SIGUSR1", "SIGUSR1" )]
    [InlineData( "defaultColor", "red", "Red" )]
    public void ACaptionIsSentenceCaseWithTheWordsOfANameApart( string key, string value, string caption )
    {
        Assert.Equal( caption, ChoiceCaptions.Caption( key, value, text: ConfiguratorText.English.Choices ) );
    }

    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task NoChoiceOnAnyPageShowsARawLowercaseValue( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var checkedItems = 0;
            foreach ( var page in Pages )
            {
                EditorTests.SelectSection( window, page );
                await AboutWindowTests.Settle( );
                foreach ( var combo in Choices( window ) )
                {
                    foreach ( var caption in Captions( combo ) )
                    {
                        Assert.False( IsRaw( caption ), page + ": " + combo.Name + " shows '" + caption + "'" );
                        checkedItems++;
                    }
                }
            }

            Assert.True( checkedItems > 50 );
        } );
    }

    [AvaloniaFact]
    public async Task TheHaloKeepsItsWrittenValuesButShowsOffOnAndAuto( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            window.Width = 640;
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var halo = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "strokeHalo" ) );

            Assert.Equal( ["off", "on", "auto"], halo.ItemsSource!.Cast<string>( ) );
            Assert.Equal( ["Off", "On", "Auto"], Captions( halo ) );
            Assert.Contains( halo.GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "Off" );

            halo.SelectedItem = "on";
            window.UpdateLayout( );

            Assert.Equal( SharpMarker.Config.StrokeHalo.On, document.Config.Drawing.StrokeHalo );
            Assert.Contains( halo.GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "On" );
            await Task.CompletedTask;
        } );
    }

    private static ComboBox[] Choices( Window window ) => window
        .GetVisualDescendants( )
        .OfType<ComboBox>( )
        .Where( IsChoice )
        .ToArray( );

    /// <summary>Whether a caption is a value shown as it is stored. A value cannot start with a digit, so "1080p" was written for people.</summary>
    private static bool IsRaw( string caption ) => caption.Length == 0 || char.IsLetter( caption[0] ) && caption == caption.ToLowerInvariant( );

    private static bool IsChoice( ComboBox combo ) => combo.ItemTemplate is not null && combo.IsEffectivelyVisible && !IsFontBox( combo );

    private static bool IsFontBox( ComboBox combo ) => combo.Name?.StartsWith( FieldNames.Of( SettingsCatalogNames.Drawing, "font" ),
        StringComparison.Ordinal ) == true;

    private static string[] Captions( ComboBox combo ) => combo
        .Items.OfType<object>( )
        .Select( item => TextOf( combo.ItemTemplate!.Build( item )! ) )
        .ToArray( );

    private static string TextOf( Control built ) => built
        .GetSelfAndVisualDescendants( )
        .OfType<TextBlock>( )
        .Select( text => text.Text ?? "" )
        .FirstOrDefault( text => text.Length > 0 ) ?? "";
}
