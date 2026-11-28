using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The commands that choose a tool are ticked from the same table they run from: each exactly while its tool is chosen. The toolbar, menus
/// and palette ask for every tool button and row each time they are built, so asking allocates nothing.
/// </summary>
public sealed class ToolCommandTickTests
{
    private static readonly string[] ToolCommands =
    [
        CommandNames.EnterPenMode, CommandNames.ToggleShapePen, CommandNames.EnterLineMode, CommandNames.EnterRectangleMode,
        CommandNames.EnterEllipseMode, CommandNames.EnterArrowMode, CommandNames.EnterSelectMode, CommandNames.EnterTextMode,
        CommandNames.EnterStampMode, CommandNames.EnterCalloutMode, CommandNames.EnterHighlighterMode, CommandNames.EnterObjectEraserMode,
        CommandNames.EnterRedactionMode
    ];

    [Fact]
    public void EachToolCommandIsTickedExactlyWhileItsToolIsChosen( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        foreach ( var chosen in ToolCommands )
        {
            s.Command( chosen );
            foreach ( var name in ToolCommands )
            {
                Assert.True( name == chosen == s.App.Widgets.IsChecked( name ), $"{name} with {chosen} chosen" );
            }
        }
    }

    [Fact]
    public void AskingWhetherToolCommandsAreTickedAllocatesNothing( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.EnterObjectEraserMode );

        Ask( s );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var round = 0; round < 100; round++ )
        {
            Ask( s );
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
    }

    private static void Ask( Scenario s )
    {
        foreach ( var name in ToolCommands )
        {
            _ = s.App.Widgets.IsChecked( name );
        }
    }
}
