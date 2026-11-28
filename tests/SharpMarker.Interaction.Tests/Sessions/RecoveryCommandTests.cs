using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class RecoveryCommandTests
{
    [Theory]
    [InlineData( "language" )]
    [InlineData( "locale" )]
    [InlineData( "chinese" )]
    [InlineData( "中文" )]
    [InlineData( "语言" )]
    [InlineData( "简体中文" )]
    [InlineData( "体中文" )]
    public void UnrelatedTranslationsKeepRecoveryAliasesInPaletteAndHelp( string query )
    {
        var text = UiText.English with { Commands = new RecoveryLanguageFixture( ) };
        var s = Scenario.Start( uiText: text );
        Assert.Contains( s.App.Commands.Search( query ), command => command.Id.Value == "app.interface-language" );
        s.Command( CommandNames.ToggleHelp ).Text( query );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.HelpRow && node.Payload is WidgetVisual { Label: "陌生标题" } );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HelpKeepsTheKeylessCommandAndDisplaysItsConfiguredChord( bool bound )
    {
        var config = new AppConfig( );
        if ( bound )
        {
            config = config with
            {
                Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add(
                new( CommandIds.AppInterfaceLanguage ), ["Ctrl+Alt+Shift+9"] )
            };
        }

        var s = Scenario.Start( config: config );
        s.Command( CommandNames.ToggleHelp );
        if ( bound )
        {
            s.Text( "Ctrl+Shift+Alt+9" );
        }

        else
        {
            s.Text( "Interface language" );
        }

        var row = Assert.Single( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Interface language…" } );
        Assert.Equal( bound ? "Ctrl+Shift+Alt+9" : "", Assert.IsType<WidgetVisual>( row.Payload ).Shortcut );
    }
}
