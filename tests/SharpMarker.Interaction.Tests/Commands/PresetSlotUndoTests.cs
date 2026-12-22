using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotUndoTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ClearingASlotOffersUndoThatPutsItBackAndSavesIt( bool notices )
    {
        var s = Scenario
            .Start( new( ) { Toolbar = new( ) { ShowPresetToasts = notices } } )
            .Command( CommandNames.EnterRectangleMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        var kept = Slot( s );
        Assert.False( s.App.NoticeToastShown );

        s.Key( "Ctrl+1" );
        Assert.Null( Slot( s ) );
        Assert.Equal( "Cleared preset 1", ResultButtonTests.Message( s ) );

        ResultButtonTests.Click( s, "Undo" );
        Assert.Equal( kept, Slot( s ) );
        Assert.Equal( kept, LastSaved( s ) );
        Assert.False( s.App.NoticeToastShown );
    }

    [Fact]
    public void SavingOverAnotherToolOffersUndoThatPutsTheOldOneBack( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        var kept = Slot( s );
        s
            .Command( CommandNames.EnterHighlighterMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.Equal( Tool.Highlighter, LastSaved( s )!.Tool );
        Assert.StartsWith( "Saved preset 1: Highlighter", ResultButtonTests.Message( s ), StringComparison.Ordinal );

        ResultButtonTests.Click( s, "Undo" );
        Assert.Equal( kept, Slot( s ) );
        Assert.Equal( kept, LastSaved( s ) );
    }

    [Fact]
    public void SavingIntoAnEmptySlotOrTheSameToolAgainLosesNothingAndOffersNoUndo( )
    {
        var s = Scenario
            .Start( )
            .Command( PresetSlotCommands.Save( 1 ) )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.False( s.App.NoticeToastShown );
        Assert.StartsWith( "Saved preset 1: Pen", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void AnUndoKeptFromAnOlderChangeLeavesASlotChangedSinceAsItIs( )
    {
        var s = Scenario
            .Start( )
            .Command( PresetSlotCommands.Save( 1 ) )
            .Command( PresetSlotCommands.Clear( 1 ) );

        var undo = ResultButtonTests.Action( s, "Undo" );
        s
            .Command( CommandNames.EnterRectangleMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        var newer = Slot( s );
        Assert.False( s.App.NoticeToastShown );

        undo.Run( );
        Assert.Equal( newer, Slot( s ) );
    }

    private static PresetSlot? Slot( Scenario s ) => s.App.State.StyleLibrary.PresetSlots[0];

    private static PresetSlot? LastSaved( Scenario s ) => s.Effects.OfType<SaveStyleLibrary>( ).Last( ).Slots[0];
}
