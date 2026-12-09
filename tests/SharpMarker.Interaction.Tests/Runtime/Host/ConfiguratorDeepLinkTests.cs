using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ConfiguratorDeepLinkTests
{
    [Theory]
    [InlineData( CommandNames.OpenConfiguratorKeybindings, ConfiguratorSections.Keybindings )]
    [InlineData( CommandNames.OpenConfiguratorBoards, ConfiguratorSections.Boards )]
    [InlineData( CommandNames.OpenConfiguratorPresets, ConfiguratorSections.Presets )]
    [InlineData( CommandNames.OpenConfiguratorOnboardingHints, ConfiguratorSections.Overlay )]
    [InlineData( CommandNames.OpenInterfaceLanguage, "ui" )]
    [InlineData( CommandNames.OpenInputHudSettings, "inputHud" )]
    [InlineData( CommandNames.OpenClickHighlightSettings, "clickHighlight" )]
    [InlineData( CommandNames.OpenSessionSettings, "session" )]
    [InlineData( "open_whats_new", "whats-new" )]
    public void DeepLinksShareCompanionAdmissionCancellationAndFailureNotices( string command, string section )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 300 )
            .Move( 340, 340 )
            .Command( command );
        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );

        s
            .Release( )
            .Command( command );
        var request = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( section, request.Section );
        if ( command == CommandNames.OpenInterfaceLanguage )
        {
            Assert.Equal( ConfiguratorFieldTarget.Language, request.Field );
            Assert.Empty( s.App.Commands.Get( command ).Specification.DefaultBindings );
        }

        Assert.Contains( "configurator", s.Surfaces );

        s.Command( command );

        Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        s.Complete( request, new OperationFailure( "Configurator missing" ) );

        Assert.Equal( "Configurator missing", s.App.State.Notices.Text );
        Assert.DoesNotContain( "configurator", s.Surfaces );

        s
            .Command( command )
            .Key( TestKeys.Escape );

        var next = s.Effects
            .OfType<LaunchConfigurator>( )
            .Last( );
        Assert.Contains( s.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == next.Operation );
        s.Complete( next, new OperationMessage( "Canceled" ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Configurator ) );
    }

    [Theory]
    [InlineData( "What's new", false )]
    [InlineData( "更新内容", true )]
    public void ThePaletteOpensWhatsNewInEitherLanguage( string query, bool chinese )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false } };
        var s = Scenario.Start( config, uiText: chinese ? UiText.SimplifiedChinese : UiText.English );

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( query )
            .Key( TestKeys.Enter );

        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "whats-new", launch.Section );
    }
}
