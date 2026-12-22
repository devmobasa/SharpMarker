using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageSwitchStateTests
{
    [AvaloniaTheory]
    [InlineData( "invalid id" )]
    [InlineData( "board-1" )]
    public async Task SwitchKeepsOnlyTheBoardProblemThatWasShownBeforeIt( string invalidId )
    {
        await Run( "boards", async host =>
        {
            host.Click( BoardsNames.AddTemplate );
            host.Click( BoardsNames.AddTemplate );
            var name = BoardsNames.Template( 1, BoardsNames.Id );
            host.Type( name, invalidId );
            var problem = AutomationProperties.GetHelpText( host.Find<TextBox>( name ) );
            Assert.False( string.IsNullOrEmpty( problem ) );
            Assert.Null( BoardProblem( host, 0 ) );
            Assert.Equal( problem, BoardProblem( host, 1 ) );

            await SwitchOverDrafts( host );

            Assert.Null( BoardProblem( host, 0 ) );
            Assert.Equal( "[!! " + problem + " !!]", BoardProblem( host, 1 ) );
            Assert.Equal( BoardProblem( host, 1 ), AutomationProperties.GetHelpText( host.Find<TextBox>( name ) ) );
            Assert.Equal( invalidId, host.Find<TextBox>( name ).Text );
            Assert.False( host.Document.Dirty );
        } );
    }

    private static string? BoardProblem( PresetsTestHost host, int number )
    {
        BoardGalleryTestActions.Select( host.Window, "board-" + (number + 1) );

        return host.Find<Border>( BoardsNames.Template( number, BoardsNames.Card ) )
            .GetLogicalDescendants( )
            .OfType<TextBlock>( )
            .Where( text => text.IsEffectivelyVisible && AutomationProperties.GetLiveSetting( text ) == AutomationLiveSetting.Polite )
            .Select( text => text.Text )
            .SingleOrDefault( );
    }
}
