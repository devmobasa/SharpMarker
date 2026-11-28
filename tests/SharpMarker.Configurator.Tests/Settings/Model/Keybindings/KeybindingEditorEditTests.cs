using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings model's edits: normalisation, pending conflicts and how each is resolved.</summary>
public sealed class KeybindingEditorEditTests
{
    private const string Fresh = "Ctrl+Shift+Alt+9";

    private static AppConfig Applied( KeybindingEdit edit )
    {
        Assert.False( edit.IsPending );

        return edit.Config;
    }

    private static PendingConflict Pending( KeybindingEdit edit )
    {
        Assert.NotNull( edit.Pending );

        return edit.Pending;
    }

    private static string[] Chords( AppConfig config, CommandId id ) => [.. config.Keybindings[id]];

    private static void AssertNoConflicts( AppConfig config )
    {
        Assert.Equal( 0, new KeybindingEditor( config ).Count( KeybindingFilter.Conflicts ) );
        Assert.DoesNotContain( BindingValidation.Diagnose( config ), issue => issue.Kind == BindingIssueKind.Collision );
    }

    [Fact]
    public void AddAppendsAChordToTheEffectiveChordsAndRecordsTheCommandInTheOrder( )
    {
        var config = Applied( new KeybindingEditor( new AppConfig( ) ).Add( Pen, "ctrl+alt+shift+9" ) );

        Assert.Equal( ["F", Fresh], Chords( config, Pen ) );
        Assert.Equal( [Pen], config.KeybindingOrder );
    }

    [Fact]
    public void AddingAChordTheCommandAlreadyHasChangesNothing( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+J"]) ) );

        Assert.Same( editor.Config, Applied( editor.Add( Pen, "ctrl+j" ) ) );
        Assert.Same( editor.Config, Applied( new KeybindingEditor( editor.Config ).Add( Palette, "Ctrl+K" ) ) );
        Assert.Same( editor.Config, Applied( editor.Add( Pen, "Ctrl+Nonsense" ) ) );
    }

    [Fact]
    public void AddingToACommandKeepsTheOrderOfTheEntriesItAlreadyHas( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+J"]), (ShapePen, ["Ctrl+L"]) ) );

        var config = Applied( editor.Add( Pen, Fresh ) );

        Assert.Equal( [Pen, ShapePen], config.KeybindingOrder );
        Assert.Equal( [Pen, ShapePen], Applied( new KeybindingEditor( config ).Add( ShapePen, "Ctrl+M" ) ).KeybindingOrder );
    }

    [Fact]
    public void EntriesMissingFromTheOrderKeepTheirPlaceWhenAnotherCommandIsEdited( )
    {
        var config = new AppConfig( )
        {
            Keybindings = new AppConfig( ).Keybindings.SetItem( ShapePen, ["Ctrl+L"] )
        };

        var edited = Applied( new KeybindingEditor( config ).Add( Pen, Fresh ) );

        Assert.Equal( [ShapePen, Pen], edited.KeybindingOrder );
    }

    [Fact]
    public void AddingADefaultChordOfAnotherCommandIsPendingAndLeavesTheConfigurationAlone( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var edit = editor.Add( Pen, "Ctrl+K" );

        Assert.Same( editor.Config, edit.Config );
        var pending = Pending( edit );
        Assert.Equal( Pen, pending.Command );
        Assert.Equal( "Ctrl+K", pending.Display );
        Assert.Equal( [Palette], Assert.Single( pending.Conflicts ).Others );
        Assert.False( pending.CanSwap );
    }

    [Fact]
    public void ReplaceTakesTheChordFromADefaultOwnerAndLeavesItUnbound( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var config = editor.ResolveReplace( Pending( editor.Add( Pen, "Ctrl+W" ) ) );

        Assert.Equal( ["F", "Ctrl+W"], Chords( config, Pen ) );
        Assert.Empty( Chords( config, Whiteboard ) );
        Assert.Equivalent( new[] { Pen, Whiteboard }, config.KeybindingOrder );
        AssertNoConflicts( config );
        Assert.True( new KeybindingEditor( config ).Find( Whiteboard )!.IsUnbound );
    }

    [Fact]
    public void ReplaceTakesTheChordFromAnExplicitOwnerAndKeepsItsOtherChords( )
    {
        var editor = new KeybindingEditor( With( (ShapePen, ["Ctrl+Shift+J", "Ctrl+Shift+Alt+7"]) ) );

        var config = editor.ResolveReplace( Pending( editor.Add( Pen, "ctrl+shift+j" ) ) );

        Assert.Equal( ["Ctrl+Shift+Alt+7"], Chords( config, ShapePen ) );
        AssertNoConflicts( config );
    }

    [Fact]
    public void ReplaceTakesTheChordFromEveryOwner( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+Shift+J"]), (ShapePen, ["Ctrl+Shift+J"]) ) );

        var pending = Pending( editor.Add( Undo, "Ctrl+Shift+J" ) );
        var config = editor.ResolveReplace( pending );

        Assert.Equal( 2, Assert.Single( pending.Conflicts ).Others.Length );
        Assert.False( pending.CanSwap );
        Assert.Contains( "Ctrl+Shift+J", Chords( config, Undo ) );
        Assert.Empty( Chords( config, Pen ) );
        Assert.Empty( Chords( config, ShapePen ) );
        AssertNoConflicts( config );
    }

    [Fact]
    public void ReplaceAtPutsTheChordWhereTheOldOneWasAndRepeatsAreNotKept( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+J", "Ctrl+L"]) ) );

        Assert.Equal( [Fresh, "Ctrl+L"], Chords( Applied( editor.ReplaceAt( Pen, 0, Fresh ) ), Pen ) );
        Assert.Equal( ["Ctrl+L"], Chords( Applied( editor.ReplaceAt( Pen, 0, "ctrl+l" ) ), Pen ) );
        Assert.Same( editor.Config, Applied( editor.ReplaceAt( Pen, 0, "ctrl+j" ) ) );
        Assert.Same( editor.Config, Applied( editor.ReplaceAt( Pen, 5, Fresh ) ) );
        Assert.Same( editor.Config, Applied( editor.ReplaceAt( Pen, -1, Fresh ) ) );
    }

    [Fact]
    public void ReplacingTheLastDifferenceWithTheDefaultRemovesTheEntryFromBothCollections( )
    {
        var editor = new KeybindingEditor( With( (Pen, [Fresh]), (ShapePen, ["Ctrl+L"]) ) );

        var config = Applied( editor.ReplaceAt( Pen, 0, "f" ) );

        Assert.DoesNotContain( Pen, config.Keybindings.Keys );
        Assert.Equal( [ShapePen], config.KeybindingOrder );
    }

    [Fact]
    public void ReplacingOntoAnotherCommandsChordIsPendingAndSwapGivesThemTheOldChord( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var pending = Pending( editor.ReplaceAt( Pen, 0, "Ctrl+K" ) );
        var config = editor.ResolveSwap( pending );

        Assert.True( pending.CanSwap );
        Assert.Equal( ["Ctrl+K"], Chords( config, Pen ) );
        Assert.Equal( ["F", "Ctrl+Shift+P"], Chords( config, Palette ) );
        AssertNoConflicts( config );
    }

    [Fact]
    public void SwapIsNotOfferedWhenTheOldChordWouldCollideWithAThirdCommand( )
    {
        var copy = new CommandId( CommandIds.EditCopy );
        var editor = new KeybindingEditor( new AppConfig( ) );

        var pending = Pending( editor.ReplaceAt( copy, 0, "Ctrl+Z" ) );

        Assert.False( pending.CanSwap );
        var config = editor.ResolveSwap( pending );
        Assert.Equal( ["Ctrl+Z", "Ctrl+Alt+C"], Chords( config, copy ) );
        Assert.DoesNotContain( BindingValidation.Diagnose( config ), issue => issue.Kind == BindingIssueKind.Collision );
    }

    [Fact]
    public void SwapIsStillOfferedWhenItLeavesNoConflict( )
    {
        var pending = Pending( new KeybindingEditor( new AppConfig( ) ).ReplaceAt( Pen, 0, "Ctrl+K" ) );

        Assert.True( pending.CanSwap );
    }

    [Fact]
    public void SwapKeepsThePlaceOfTheChordInTheOtherCommandsList( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+J"]), (Palette, ["Ctrl+K", "Ctrl+M"]) ) );

        var config = editor.ResolveSwap( Pending( editor.ReplaceAt( Pen, 0, "Ctrl+K" ) ) );

        Assert.Equal( ["Ctrl+J", "Ctrl+M"], Chords( config, Palette ) );
        Assert.Equal( ["Ctrl+K"], Chords( config, Pen ) );
    }

    [Fact]
    public void ReplacingTheSameConflictInsteadOfSwappingLeavesTheOtherCommandUnbound( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var config = editor.ResolveReplace( Pending( editor.ReplaceAt( Pen, 0, "Ctrl+W" ) ) );

        Assert.Equal( ["Ctrl+W"], Chords( config, Pen ) );
        Assert.Empty( Chords( config, Whiteboard ) );
    }

    [Fact]
    public void SwapFallsBackToReplaceWhenThereIsNothingToSwap( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var pending = Pending( editor.Add( Pen, "Ctrl+K" ) );

        Assert.False( pending.CanSwap );
        Assert.Equal( Chords( editor.ResolveReplace( pending ), Palette ), Chords( editor.ResolveSwap( pending ), Palette ) );
    }

    [Fact]
    public void SwapIsNotOfferedWhenSeveralCommandsHoldTheChord( )
    {
        var editor = new KeybindingEditor( With( (ShapePen, ["Ctrl+Shift+J"]), (Undo, ["Ctrl+Shift+J"]) ) );

        Assert.False( Pending( editor.ReplaceAt( Pen, 0, "Ctrl+Shift+J" ) ).CanSwap );
    }

    [Fact]
    public void RemoveAtDropsOneChordAndNormalisesToTheDefaults( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["F", Fresh]) ) );

        var config = Applied( editor.RemoveAt( Pen, 1 ) );

        Assert.Empty( config.Keybindings );
        Assert.Empty( config.KeybindingOrder );
        Assert.Same( editor.Config, Applied( editor.RemoveAt( Pen, 2 ) ) );
    }

    [Fact]
    public void RemovingTheLastChordOfACommandWithDefaultsWritesAnExplicitEmptyList( )
    {
        var config = Applied( new KeybindingEditor( new AppConfig( ) ).RemoveAt( Pen, 0 ) );

        Assert.Empty( Chords( config, Pen ) );
        Assert.Equal( [Pen], config.KeybindingOrder );
        Assert.True( new KeybindingEditor( config ).Find( Pen )!.IsUnbound );
    }

    [Fact]
    public void RemovingTheLastChordOfACommandWithoutDefaultsRemovesItsEntry( )
    {
        var editor = new KeybindingEditor( With( (NoDefault, [Fresh]) ) );

        var config = Applied( editor.RemoveAt( NoDefault, 0 ) );

        Assert.Empty( config.Keybindings );
        Assert.Empty( config.KeybindingOrder );
    }

    [Fact]
    public void ResetDropsTheEntryAndDoesNothingForAnUnmodifiedCommand( )
    {
        var editor = new KeybindingEditor( With( (Pen, [Fresh]), (ShapePen, ["Ctrl+L"]) ) );

        var config = Applied( editor.Reset( Pen ) );

        Assert.Equal( [ShapePen], config.Keybindings.Keys );
        Assert.Equal( [ShapePen], config.KeybindingOrder );
        Assert.Same( editor.Config, Applied( editor.Reset( Undo ) ) );
    }

    [Fact]
    public void ResetSeveralCommandsKeepsTheOthers( )
    {
        var editor = new KeybindingEditor( With( (Pen, [Fresh]), (ShapePen, ["Ctrl+L"]), (Undo, ["Ctrl+M"]) ) );

        var config = Applied( editor.Reset( [Pen, Undo, Palette] ) );

        Assert.Equal( [ShapePen], config.Keybindings.Keys );
    }

    [Fact]
    public void ResetAllClearsEveryBindableEntryAndKeepsUnsupportedOnes( )
    {
        var unknown = new CommandId( "no.such-command" );
        var config = With( (Pen, [Fresh]), (Undo, []), (unknown, ["Ctrl+Q"]) );

        var reset = Applied( new KeybindingEditor( config ).ResetAll( ) );

        Assert.Equal( [unknown], reset.Keybindings.Keys );
        Assert.Equal( [unknown], reset.KeybindingOrder );
    }

    [Fact]
    public void ResettingToADefaultAnotherCommandNowHoldsIsPendingAndReplaceTakesItBack( )
    {
        var editor = new KeybindingEditor( With( (Palette, ["F"]), (Pen, ["Ctrl+K"]) ) );

        var pending = Pending( editor.Reset( Palette ) );
        var config = editor.ResolveReplace( pending );

        Assert.Equal( "Ctrl+K", pending.Display );
        Assert.Equal( [Pen], Assert.Single( pending.Conflicts ).Others );
        Assert.DoesNotContain( Palette, config.Keybindings.Keys );
        Assert.Empty( Chords( config, Pen ) );
        AssertNoConflicts( config );
    }

    [Fact]
    public void ResettingEveryCommandTogetherNeverConflicts( )
    {
        var editor = new KeybindingEditor( With( (Palette, ["F"]), (Pen, ["Ctrl+K"]) ) );

        Assert.Empty( Applied( editor.ResetAll( ) ).Keybindings );
        Assert.Empty( Applied( editor.Reset( [Pen, Palette] ) ).Keybindings );
    }

    [Fact]
    public void KeepHereResolvesAConflictAlreadyInTheFileInFavourOfOneCommand( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+W"]) ) );

        var forWhiteboard = editor.KeepHere( Whiteboard, "Ctrl+W" );
        var forPen = editor.KeepHere( Pen, "ctrl+w" );

        Assert.Empty( Chords( forWhiteboard, Pen ) );
        Assert.DoesNotContain( Whiteboard, forWhiteboard.Keybindings.Keys );
        Assert.Equal( ["Ctrl+W"], Chords( forPen, Pen ) );
        Assert.Empty( Chords( forPen, Whiteboard ) );
        AssertNoConflicts( forWhiteboard );
        AssertNoConflicts( forPen );
    }

    [Fact]
    public void KeepHereDoesNothingForAChordThatIsNotInConflict( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+J"]) ) );

        Assert.Same( editor.Config, editor.KeepHere( Pen, "Ctrl+J" ) );
        Assert.Same( editor.Config, editor.KeepHere( Pen, "Ctrl+Nonsense" ) );
    }

    [Fact]
    public void AddingAChordToACommandInTheDefaultShareMakesTheShareAConflictAndSoItIsPending( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        var pending = Pending( editor.Add( Copy, "Ctrl+Shift+Alt+J" ) );

        Assert.Equal( "Ctrl+C", pending.Display );
        Assert.Equal( [ClipboardFull], Assert.Single( pending.Conflicts ).Others );
    }

    [Fact]
    public void SetChordsReplacesTheWholeListAndRaisesConflictsLikeAnyEdit( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Equal( [Fresh, "Ctrl+L"], Chords( Applied( editor.SetChords( Pen, [Fresh, "ctrl+l", "Ctrl+L", "bad"] ) ), Pen ) );
        Assert.Same( editor.Config, Applied( editor.SetChords( Pen, ["f"] ) ) );
        Assert.Empty( Applied( editor.SetChords( Pen, [] ) ).Keybindings[Pen] );
        Assert.Equal( "Ctrl+K", Pending( editor.SetChords( Pen, ["Ctrl+K"] ) ).Display );
    }
}
