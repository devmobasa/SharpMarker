using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

public sealed class MessageSettingsTests
{
    [Theory]
    [InlineData( "en" )]
    [InlineData( "zh-CN" )]
    public void EveryMessageSettingHasALabelDescriptionGroupAndUnits( string language )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        foreach ( var key in new[] { "noticeMs", "toastMs", "toastPauseOnHover", "decisionPosition", "decisionLater" } )
        {
            var setting = SettingsCatalog.Setting( "overlay", key, text );
            Assert.False( string.IsNullOrWhiteSpace( setting.Label ) );
            Assert.False( string.IsNullOrWhiteSpace( setting.Description ) );
            Assert.Equal( "messages", SettingsCatalog.Structure( "overlay", key ).Group );
            Assert.Equal( key is "noticeMs" or "toastMs", setting.Unit is not null );
        }

        Assert.Equal( (2000m, 30000m, 100m), SettingRanges.Of( "overlay", "noticeMs" ) );
        Assert.Equal( (3000m, 60000m, 100m), SettingRanges.Of( "overlay", "toastMs" ) );
        Assert.Equal( ["bottomLeft", "bottomRight", "topCenter"], EnumChoices.SerializedTokens( typeof( DecisionPosition ) ) );
        Assert.Equal( ["untilRestart", "untilNextOpening", "untilChanged"], EnumChoices.SerializedTokens( typeof( DecisionLater ) ) );
        foreach ( var choice in new[] { "bottomLeft", "bottomRight", "topCenter", "untilRestart", "untilNextOpening", "untilChanged" } )
        {
            Assert.NotEqual( choice, text.Choices.Values[choice] );
        }
    }
}
