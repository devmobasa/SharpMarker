using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CanvasPasteHelpTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void HelpExplainsBothPasteModesInBothLanguages( bool chinese, bool quick )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var s = Scenario.Start( size: new( 1600, 2400 ), uiText: ui );
        s.Command( quick ? CommandNames.ToggleQuickHelp : CommandNames.ToggleHelp );
        var rows = s.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .ToArray( );
        Assert.Contains( rows, row => row.Detail?.EndsWith( ui.CommandPanel.Paste[CanvasPasteTextKey.PasteHelp], StringComparison.Ordinal ) == true );
        Assert.Contains( rows, row => row.Detail?.EndsWith( ui.CommandPanel.Paste[CanvasPasteTextKey.NotesHelp], StringComparison.Ordinal ) == true );
    }

    [Fact]
    public void PasteAsNotesIsSearchableBindableAndInTheCanvasInsertMenuWithoutADefaultKey( )
    {
        var s = Scenario.Start( );
        var command = s.App.Commands.Get( CommandNames.PasteAsNotes );
        Assert.Empty( command.Specification.DefaultBindings );
        Assert.Contains( command, s.App.Commands.Search( "paste notes" ) );
        var entries = MenuEntries.For( "insert", UiText.English.Menus );
        Assert.Contains( CommandNames.PasteAsNotes, entries.Select( entry => entry.Command ) );
        var config = new AppConfig
        {
            Keybindings = new AppConfig( ).Keybindings.SetItem( new( "edit.paste-as-notes" ), ["Ctrl+Shift+V"] )
        };

        s.App.ApplyConfiguration( config );
        s.Key( "Ctrl+Shift+V" );
        Assert.True( Assert.Single( s.Effects.OfType<ReadPaste>( ) ).AsNotes );
    }
}
