using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings model's rows, filters and search, with no window.</summary>
public sealed class KeybindingEditorTests
{
    internal static readonly CommandId Pen = new( CommandIds.ToolPen );

    internal static readonly CommandId Palette = new( "input.open-command-palette" );

    /// <summary>A command with one default chord, Ctrl+W; the palette has two since it gained Wayscriber's Ctrl+Shift+P.</summary>
    internal static readonly CommandId Whiteboard = new( "background.toggle-whiteboard" );

    internal static readonly CommandId ShapePen = new( "tool.shape-pen" );

    internal static readonly CommandId Undo = new( "edit.undo" );

    internal static readonly CommandId Copy = new( "edit.copy" );

    internal static readonly CommandId ClipboardFull = new( "share.capture-clipboard-full" );

    internal static readonly CommandId NoDefault = new( "app.open-configurator-keybindings" );

    internal static AppConfig With( params (CommandId Id, string[] Chords)[] entries )
    {
        var config = new AppConfig( );
        foreach ( var (id, chords) in entries )
        {
            config = config with
            {
                Keybindings = config.Keybindings.SetItem( id, [.. chords] ),
                KeybindingOrder = config.KeybindingOrder.Add( id )
            };
        }

        return config;
    }

    private static CommandId[] Ids( IEnumerable<KeybindingEntry> entries ) => [.. entries.Select( entry => entry.Command.Id )];

    private static int BoundNowhereByDefault( ) => CommandSpecifications.All.Count( command => command is { Bindable: true, DefaultBindings.IsEmpty: true } );

    [Fact]
    public void TheDefaultConfigurationHasNoModifiedRowsAndNoConflicts( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Equal( CommandSpecifications.All.Count( command => command.Bindable ), editor.Rows.Length );
        Assert.Equal( 0, editor.Count( KeybindingFilter.Modified ) );
        Assert.Equal( 0, editor.Count( KeybindingFilter.Conflicts ) );
        Assert.Equal( ["Ctrl+K", "Ctrl+Shift+P"], editor.Find( Palette )!.Chords );
        Assert.All( editor.Rows, entry => Assert.Equal( entry.Defaults, entry.Chords ) );
    }

    [Fact]
    public void TheClipboardCommandsShareCtrlCByDefaultWithoutAConflict( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Equal( ["Ctrl+C", "Ctrl+Alt+C"], editor.Find( Copy )!.Chords );
        Assert.Equal( ["Ctrl+C"], editor.Find( ClipboardFull )!.Chords );
        Assert.False( editor.Find( Copy )!.HasConflict );
        Assert.False( editor.Find( ClipboardFull )!.HasConflict );
    }

    [Fact]
    public void ChordsCompareInCanonicalFormSoSpellingIsNotAModification( )
    {
        var editor = new KeybindingEditor( With( (Whiteboard, ["ctrl+w"]), (Pen, ["f"]) ) );

        Assert.False( editor.Find( Whiteboard )!.Modified );
        Assert.False( editor.Find( Pen )!.Modified );
        Assert.True( editor.Find( Whiteboard )!.Explicit );
        Assert.Equal( ["Ctrl+W"], editor.Find( Whiteboard )!.Displays );
        Assert.Equal( 0, editor.Count( KeybindingFilter.Modified ) );
    }

    [Fact]
    public void ReorderedChordsAreNotAModification( )
    {
        var spec = CommandSpecifications.All.First( command => command is { Bindable: true, DefaultBindings.Length: > 1 } );
        var reversed = spec.DefaultBindings.Reverse( ).ToArray( );

        Assert.False( new KeybindingEditor( With( (spec.Id, reversed) ) ).Find( spec.Id )!.Modified );
    }

    [Fact]
    public void EachFilterListsItsRowsAndCountsThem( )
    {
        var editor = new KeybindingEditor( With( (ShapePen, ["Ctrl+Shift+Alt+8"]), (Undo, []), (Pen, ["Ctrl+K"]) ) );

        Assert.Equal( editor.Rows.Length, editor.Count( KeybindingFilter.All ) );
        Assert.Equivalent( new[] { ShapePen, Undo, Pen }, Ids( editor.Query( KeybindingFilter.Modified, "", ConfiguratorText.English.Commands ) ) );
        Assert.Equal( 3, editor.Count( KeybindingFilter.Modified ) );
        Assert.Equivalent( new[] { Palette, Pen }, Ids( editor.Query( KeybindingFilter.Conflicts, "", ConfiguratorText.English.Commands ) ) );
        Assert.Equal( 2, editor.Count( KeybindingFilter.Conflicts ) );
        Assert.Equal( BoundNowhereByDefault( ) + 1, editor.Count( KeybindingFilter.Unbound ) );
        Assert.Contains( Undo, Ids( editor.Query( KeybindingFilter.Unbound, "", ConfiguratorText.English.Commands ) ) );
        Assert.DoesNotContain( Pen, Ids( editor.Query( KeybindingFilter.Unbound, "", ConfiguratorText.English.Commands ) ) );
    }

    [Fact]
    public void ConflictsNameTheOtherCommandsIncludingOnesThatOnlyHoldTheChordByDefault( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+K"]) ) );

        var conflict = Assert.Single( editor.Find( Pen )!.Conflicts );
        Assert.Equal( "Ctrl+K", conflict.Display );
        Assert.Equal( [Palette], conflict.Others );
        Assert.Equal( [Pen], Assert.Single( editor.Find( Palette )!.Conflicts ).Others );
    }

    [Fact]
    public void ConflictsBetweenExplicitCommandsAreFound( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+Shift+J"]), (ShapePen, ["ctrl+shift+j"]), (Undo, ["Ctrl+Shift+J"]) ) );

        Assert.Equal( 3, editor.Count( KeybindingFilter.Conflicts ) );
        Assert.Equal( 2, Assert.Single( editor.Find( Pen )!.Conflicts ).Others.Length );
    }

    [Fact]
    public void InvalidChordsAreIssuesOnTheirRowAndNeverConflicts( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+Nonsense"]), (ShapePen, ["Ctrl+Nonsense"]) ) );

        Assert.NotEmpty( editor.Find( Pen )!.Issues );
        Assert.Contains( "Ctrl+Nonsense", editor.Find( Pen )!.Issues[0].Binding, StringComparison.Ordinal );
        Assert.False( editor.Find( Pen )!.HasConflict );
        Assert.Empty( editor.Find( Palette )!.Issues );
    }

    [Theory]
    [InlineData( "palette" )]
    [InlineData( "PALETTE" )]
    [InlineData( "input" )]
    [InlineData( "ctrl+k" )]
    [InlineData( "open palette" )]
    [InlineData( "input.open-command" )]
    public void SearchMatchesLabelCategoryIdAndChordsAndEveryWordMustMatch( string search )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Contains( Palette, Ids( editor.Query( KeybindingFilter.All, search, ConfiguratorText.English.Commands ) ) );
    }

    [Fact]
    public void SearchWordsThatDoNotAllMatchOneCommandFindNothing( )
    {
        var editor = new KeybindingEditor( new AppConfig( ) );

        Assert.Empty( editor.Query( KeybindingFilter.All, "palette zebra", ConfiguratorText.English.Commands ) );
        Assert.NotEmpty( editor.Query( KeybindingFilter.All, "   ", ConfiguratorText.English.Commands ) );
    }

    [Fact]
    public void SearchFindsACommandByItsCurrentChordAndInAnyModifierOrder( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+Shift+Alt+9"]) ) );

        Assert.Equal( [Pen], Ids( editor.Query( KeybindingFilter.All, "shift+alt+9", ConfiguratorText.English.Commands ) ) );
        Assert.Equal( [Pen], Ids( editor.Query( KeybindingFilter.All, "shift+ctrl+alt+9", ConfiguratorText.English.Commands ) ) );
    }

    [Fact]
    public void SearchStillFindsACommandByTheDefaultChordItNoLongerUses( )
    {
        var editor = new KeybindingEditor( With( (Palette, ["Alt+Shift+9"]) ) );

        Assert.Equal( [Palette], Ids( editor.Query( KeybindingFilter.All, "ctrl+k", ConfiguratorText.English.Commands ) ) );
        Assert.Equal( [Palette], Ids( editor.Query( KeybindingFilter.All, "alt+shift+9", ConfiguratorText.English.Commands ) ) );
    }

    [Fact]
    public void SearchComposesWithTheFilter( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+Shift+Alt+9"]) ) );

        Assert.Equal( [Pen], Ids( editor.Query( KeybindingFilter.Modified, "tool", ConfiguratorText.English.Commands ) ) );
        Assert.Empty( editor.Query( KeybindingFilter.Conflicts, "tool", ConfiguratorText.English.Commands ) );
    }

    [Fact]
    public void FindByChordListsOnlyCommandsBoundToExactlyThatChord( )
    {
        var editor = new KeybindingEditor( With( (Pen, ["Ctrl+K", "Alt+Shift+9"]) ) );

        Assert.Equivalent( new[] { Palette, Pen }, Ids( editor.FindByChord( "ctrl+k" ) ) );
        Assert.Equal( [Pen], Ids( editor.FindByChord( "Alt+Shift+9" ) ) );
        Assert.Empty( editor.FindByChord( "Ctrl+K+K" ) );
    }

    [Fact]
    public void FindByChordIgnoresDefaultsOfCommandsThatNoLongerHoldThem( )
    {
        var editor = new KeybindingEditor( With( (Palette, ["Alt+Shift+9"]) ) );

        Assert.Equal( [Palette], Ids( editor.FindByChord( "Alt+Shift+9" ) ) );
        Assert.Empty( editor.FindByChord( "Ctrl+K" ) );
    }
}
