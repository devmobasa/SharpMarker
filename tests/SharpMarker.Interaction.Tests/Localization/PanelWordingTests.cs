using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The overlay names one thing one way: the Settings app, a size in pixels, and the key that closes a panel.</summary>
public sealed class PanelWordingTests
{
    [Theory]
    [InlineData( false, "Esc Close", "Esc Back" )]
    [InlineData( true, "Esc 关闭", "Esc 返回" )]
    public void EveryPanelFooterNamesTheClosingKeyTheSameWay( bool chinese, string close, string back )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;

        var closing = new[]
        {
            text.Popup.FooterClose, text.Popup.FooterEscape, text.ContextMenu.Footer, text.Sessions.EscapeClose, text.Sessions.NoRecent,
            text.CommandPanel.TypeToFilterScrollF1EscapeClose, text.CommandPanel.EscapeCloseScroll( "F1" )
        };

        Assert.All( closing, footer => Assert.Contains( close, footer, StringComparison.Ordinal ) );
        Assert.EndsWith( back, text.Popup.FooterBack, StringComparison.Ordinal );
    }

    [Fact]
    public void TheToolbarAndTheStatusLineWriteAThicknessTheSameWay( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );

        var nodes = s.App.Build( );
        var chip = nodes
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( widget => widget.Slider )
            .First( slider => slider?.Readout.EndsWith( "px", StringComparison.Ordinal ) == true );

        Assert.Equal( "6 px", chip!.Readout );
        Assert.Contains( s.App.UiText.Status.Pixels( 6 ), s.DisplayText( ), StringComparison.Ordinal );
        Assert.Equal( chip.Readout, s.App.UiText.Status.Pixels( 6 ) );
    }

    [Theory]
    [InlineData( false, "Open settings…", "configurator" )]
    [InlineData( true, "打开设置……", "配置器" )]
    public void TheCommandThatOpensSettingsSaysSoAndIsStillFoundByItsOldName( bool chinese, string label, string query )
    {
        var s = Scenario.Start( uiText: chinese ? UiText.SimplifiedChinese : UiText.English );

        var command = s.App.Commands.Get( CommandNames.OpenConfigurator );

        Assert.Equal( label, command.Label );
        Assert.Contains( command, s.App.Commands.Search( query ) );
    }
}
