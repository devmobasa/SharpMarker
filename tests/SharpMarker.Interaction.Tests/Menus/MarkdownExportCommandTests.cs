using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownExportCommandTests
{
    [Theory]
    [InlineData( false, "save board markdown" )]
    [InlineData( true, "保存 画板 Markdown" )]
    public void ExportIsSearchableBesidePdfInItsMenuAndHasACustomBindingWithoutADefault( bool chinese, string query )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( uiText: ui );
        var command = s.App.Commands.Get( CommandNames.SaveBoardMarkdown );
        Assert.Empty( command.Specification.DefaultBindings );
        Assert.Contains( command, s.App.Commands.Search( query ) );
        var menu = MenuEntries.For( "share", ui.Menus ).ToArray( );
        var pdf = Array.FindIndex( menu, entry => entry.Command == CommandNames.SaveBoardPdf );
        Assert.True( pdf >= 0 );
        Assert.Equal( CommandNames.SaveBoardMarkdown, menu[pdf + 1].Command );
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.SetItem( new( "share.save-board-markdown" ), ["Ctrl+Alt+Shift+M"] ) };
        s.App.ApplyConfiguration( config );
        Assert.Empty( s.App.Commands.BindingIssues );
        s.Key( "Ctrl+Alt+Shift+M" );
        Assert.Single( s.Effects.OfType<SaveBoardMarkdown>( ) );
    }

    [Theory]
    [InlineData( false, "Markdown export is disabled in config." )]
    [InlineData( true, "配置中已禁用 Markdown 导出。" )]
    public void DisabledCaptureExplainsWhyInBothLanguages( bool chinese, string reason )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( new AppConfig { Capture = new( ) { Enabled = false } }, uiText: ui );
        Assert.Equal( reason, s.App.Availability( CommandNames.SaveBoardMarkdown ).Text );
        s.Command( CommandNames.SaveBoardMarkdown );
        Assert.Empty( s.Effects.OfType<SaveBoardMarkdown>( ) );
    }

    [Fact]
    public void ARunningGestureRefusesExportWithoutChangingIt( )
    {
        var s = Scenario.Start( ).Command( CommandNames.EnterPenMode ).Press( 400, 300 ).Move( 450, 350 );
        var capture = s.App.Router.Captured;
        var session = s.Session;
        Assert.False( s.App.Availability( CommandNames.SaveBoardMarkdown ).Available );
        s.Command( CommandNames.SaveBoardMarkdown );
        Assert.Empty( s.Effects.OfType<SaveBoardMarkdown>( ) );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Same( session, s.Session );
        s.Release( );
        Assert.NotEqual( session.Document, s.Session.Document );
    }
}
