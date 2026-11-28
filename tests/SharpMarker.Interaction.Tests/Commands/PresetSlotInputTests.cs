using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotInputTests
{
    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void DigitsAndShiftedSymbolsTypeInTheEditorWithoutTouchingSlots( string command )
    {
        var s = Scenario
            .Start( )
            .Command( command )
            .Press( 300, 250 )
            .Release( );

        foreach ( var digit in "12345" )
        {
            s.Key( digit.ToString( ), text: digit.ToString( ) );
        }

        var chord = KeyChord.ResolveKeysym( '!', Modifiers.Shift, true, '1' );
        s
            .Send( new KeyEvent( 0, chord.Key, "!", true, false, chord.Modifiers ) )
            .Key( TestKeys.Enter );

        Assert.Equal( "12345!", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        Assert.All( s.App.State.StyleLibrary.PresetSlots, Assert.Null );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveStyleLibrary );
    }

    [Fact]
    public void DigitsInTheThicknessEntryChangeTheValueAndDoNotApplyOrSaveSlots( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( PresetSlotCommands.Save( 1 ) );

        var saved = s.App.State.StyleLibrary.PresetSlots;
        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:width" ).Bounds;

        var entry = Slider.CompactEntry( width ).Center;
        s
            .Press( entry.X, entry.Y )
            .Release( )
            .Key( "1", text: "1" )
            .Key( TestKeys.Digit2, text: "2" )
            .Key( TestKeys.Enter );

        Assert.Equal( 12, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( saved, s.App.State.StyleLibrary.PresetSlots );
        Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
    }

    [Fact]
    public void SlotCommandsAppearInHelpAndPaletteAndAcceptConfiguredBindings( )
    {
        var config = new AppConfig
        {
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty
                .Add( new( PresetSlotCommands.Save( 3 ) ), ["Alt+P"] )
        };

        var s = Scenario.Start( config );
        Assert.Empty( BindingValidation.Issues( config ) );
        Assert.Empty( s.App.Commands.BindingIssues );
        Assert.Contains( s.App.Commands.Search( "save preset 3" ), command => command.Name == PresetSlotCommands.Save( 3 ) );
        Assert.Contains( s.App.Commands.Help( ), command => command.Name == PresetSlotCommands.Clear( 5 ) );
        s.Key( "Shift+3" );
        Assert.Null( s.App.State.StyleLibrary.PresetSlots[2] );
        s.Key( "Alt+P" );
        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[2] );
        s.Key( "4" );
        Assert.Contains( "Shift+4", s.App.State.Notices.Text );
        s.Key( "3" );
        s
            .Command( PresetSlotCommands.Clear( 3 ) )
            .Key( "3" );

        Assert.Contains( "Alt+P saves", s.App.State.Notices.Text );
    }
}
