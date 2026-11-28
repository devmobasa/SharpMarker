using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShortcutRefusalTests
{
    [Fact]
    public void ARefusedHelpToggleExplainsWithoutEndingAHelpPointerPress( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "present.toggle-quick-help" ), ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleHelp );

        var title = s
            .App.Build( )
            .Single( node => node.Key.Owner == "help:title" ).Bounds.Center;

        s.Press( title.X - 200, title.Y );
        var session = s.Session;
        var capture = s.App.Router.Captured;
        Assert.NotNull( capture );
        Assert.Null( s.App.Widgets.TypedShape );

        s.Key( TestKeys.CtrlAltJ );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        Assert.Same( session, s.Session );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Keyboard help" } );

        s
            .Release( )
            .Key( TestKeys.CtrlAltJ );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Quick help" } );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "duplicate_board", true, false, "Finish composing text first" )]
    [InlineData( "toggle_quick_help", true, false, "Finish composing text first" )]
    [InlineData( "toggle_quick_help", true, true, "Finish composing text first" )]
    [InlineData( "reset_zoom", false, false, "Only while zoomed" )]
    [InlineData( "previous_scene", false, false, "Already at the first page" )]
    public void EligibleRefusedShortcutsExplainWithoutDisturbingText( string name, bool composing, bool help, string reason )
    {
        var config = new AppConfig( );
        var command = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag ).Get( name );
        config = config with { Keybindings = config.Keybindings.SetItem( command.Id, ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Still typing" );

        if ( composing )
        {
            s.Send( new TextPreedit( 0, "pending", 0, 7 ) );
        }

        if ( help )
        {
            s.Command( CommandNames.ToggleHelp );
        }

        var session = s.Session;
        var capture = s.App.Router.Captured;
        var surfaces = s.Surfaces;
        var draft = s.App.Widgets.TypedShape;
        var input = Assert.IsType<TextInputSnapshot>( s.App.Router.TextInput );
        s.Key( TestKeys.CtrlAltJ );
        Assert.Equal( reason, s.App.State.Notices.Text );
        Assert.Contains( s.App.Build( ), node => node.Payload is StatusVisual status && status.Notice == reason );
        Assert.Same( session, s.Session );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( surfaces, s.Surfaces );
        Assert.Equal( draft, s.App.Widgets.TypedShape );
        Assert.Equal( input, s.App.Router.TextInput );
        Assert.Equal( composing, s
            .App.Build( )
            .Any( node => node.Payload is TextSelectionVisual { Underline: true } ) );

        if ( help )
        {
            s.Command( CommandNames.ToggleHelp );
        }

        s
            .Text( " safely" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Still typing safely", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( "enter_pen_mode" )]
    public void UnboundAndTextBlockedShortcutsStaySilentAndKeepTheDraft( string? name )
    {
        var config = new AppConfig( );
        if ( name is not null )
        {
            var command = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag ).Get( name );
            config = config with { Keybindings = config.Keybindings.SetItem( command.Id, ["Ctrl+Alt+J"] ) };
        }

        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "Still typing" );

        var notice = s.App.State.Notices.Text;
        var session = s.Session;
        s.Key( TestKeys.CtrlAltJ );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Same( session, s.Session );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        s
            .Text( " safely" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Still typing safely", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }
}
