using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ShortcutChoiceTests
{
    [Theory]
    [InlineData( TestKeys.Enter )]
    [InlineData( TestKeys.Space )]
    public void HoldingTheRecordingKeyNeverRecordsItsRepeat( string key )
    {
        var s = OpenRedo( )
            .Key( key )
            .Key( key, repeat: true );

        Assert.Contains( "shortcut-capture", s.Surfaces );
        Assert.Equal( "Replacing Ctrl+Shift+Z", Line( s, 1 ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Key( TestKeys.F7 );

        Assert.Equal( ["F7", "Ctrl+Y"], Saved( s ) );
    }

    [Theory]
    [InlineData( TestKeys.Delete )]
    [InlineData( TestKeys.Backspace )]
    public void HoldingDeleteRemovesOnlyOneKey( string key )
    {
        var s = OpenRedo( )
            .Key( key )
            .Key( key, repeat: true );

        Assert.Equal( ["Ctrl+Y"], Saved( s ) );
        Assert.Single( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Equal( ["Ctrl+Y · Default", "+ Add"], Chips( s ) );
    }

    [Fact]
    public void HoldingEscapeReturnsToTheChipsWithoutClosingThem( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, repeat: true );

        Assert.Contains( "shortcut-capture", s.Surfaces );
        Assert.Equal( "Ctrl+Shift+Z · Default", Focused( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    /// <summary>A press on a chip that Enter turned into a recording ends with it: its release after Escape records nothing.</summary>
    [Fact]
    public void AChipPressedWhenEnterStartsARecordingIsNoClickAfterEscape( )
    {
        var s = OpenRedo( );
        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "shortcut-capture:chip" && node.Key.Local == 1 ).Bounds.Center;

        s
            .Press( chip.X, chip.Y )
            .Key( TestKeys.Enter )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Equal( ["Ctrl+Shift+Z · Default", "Ctrl+Y · Default", "+ Add"], Chips( s ) );
        Assert.Equal( "Ctrl+Shift+Z · Default", Focused( s ) );
        Assert.Null( Line( s, 1 ) );
    }

    [Fact]
    public void ARepeatAfterARefusedKeyCannotRecordChangedModifiers( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlK )
            .Key( "Ctrl+Alt+K", repeat: true );

        Assert.Equal( "Ctrl+K already runs Open command palette…", Refusal( s ) );
        Assert.Contains( "shortcut-capture", s.Surfaces );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Fact]
    public void ChipNavigationStillRepeats( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowRight, repeat: true );

        Assert.Equal( "+ Add", Focused( s ) );

        s.Key( TestKeys.ShiftTab )
            .Key( TestKeys.ShiftTab, repeat: true );

        Assert.Equal( "Ctrl+Shift+Z · Default", Focused( s ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReloadingChangedBindingsCancelsThePendingRecording( bool adding )
    {
        var s = OpenRedo( );
        if ( adding )
        {
            s.Key( TestKeys.End );
        }

        s.Key( TestKeys.Enter );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( RedoId, ["F8", "Ctrl+Y"] ) } );
        s.Key( TestKeys.F7 );

        Assert.Contains( "shortcut-capture", s.Surfaces );
        Assert.Equal( ["F8 · Yours", "Ctrl+Y · Default", "+ Add"], Chips( s ) );
        Assert.Equal( "Shortcuts changed; choose a key again", Refusal( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        var effectiveKeys = s.App.Commands
            .Bindings( RedoId )
            .Select( chord => chord.Chord.Key );
        Assert.Equal( [KeyCode.F8, KeyCode.Y], effectiveKeys );

        s.Key( TestKeys.Home )
            .Key( TestKeys.Enter )
            .Key( TestKeys.F7 );

        Assert.Equal( ["F7", "Ctrl+Y"], Saved( s ) );
    }

    [Fact]
    public void AnUnrelatedReloadKeepsThePendingRecording( )
    {
        var s = OpenRedo( )
            .Key( TestKeys.Enter );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( new( "edit.undo" ), ["F8"] ) } );
        s.Key( TestKeys.F7 );

        Assert.Equal( ["F7", "Ctrl+Y"], Saved( s ) );
    }

    [Fact]
    public void ReloadingTheSingleKeyRecorderAlsoReturnsToTheChips( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) )
            .Key( TestKeys.CtrlK )
            .Text( "undo" )
            .Key( TestKeys.CtrlE );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Keybindings = config.Keybindings.SetItem( new( "edit.undo" ), ["F8"] ) } );
        s.Key( TestKeys.F7 );

        Assert.Equal( ["F8 · Yours", "+ Add"], Chips( s ) );
        Assert.Equal( "Shortcuts changed; choose a key again", Refusal( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
    }

    [Theory]
    [InlineData( 480 )]
    [InlineData( 240 )]
    public void EveryLongChipAndAddStayReachableWithinTheCard( int width )
    {
        var config = new AppConfig( );
        string[] keys =
        [
            .. Enumerable
                .Range( 1, 14 )
                .Select( index => $"Ctrl+Shift+Alt+F{index}" )
        ];
        var s = Scenario.Start( config with { Keybindings = config.Keybindings.SetItem( RedoId, [.. keys] ) }, size: new( width, 400 ) )
            .Key( TestKeys.CtrlK )
            .Text( "redo" )
            .Key( TestKeys.CtrlE );

        for ( var index = 0; index <= keys.Length; index++ )
        {
            AssertVisibleChoices( s, index );
            s.Key( TestKeys.ArrowRight );
        }

        var card = s
            .App.Build( )
            .Single( node => node.Key.Owner == "shortcut-capture" ).Bounds;
        s.Move( card.Center.X, card.Center.Y )
            .Scroll( -1 );

        AssertVisibleChoices( s, keys.Length - 1 );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "shortcut-capture:chip" && node.Key.Local == keys.Length - 1 );
        s.Press( chip.Bounds.Center.X, chip.Bounds.Center.Y )
            .Release( )
            .Key( TestKeys.F7 );

        Assert.Equal( [.. keys[..^1], "F7"], Saved( s ) );

        s.Key( TestKeys.CtrlE )
            .Key( TestKeys.End );

        var add = s
            .App.Build( )
            .Single( node => node.Key.Owner == "shortcut-capture:chip" && (( WidgetVisual ) node.Payload).Label == "+ Add" );
        s.Press( add.Bounds.Center.X, add.Bounds.Center.Y )
            .Release( )
            .Key( "F8" );

        Assert.Equal( [.. keys[..^1], "F7", "F8"], Saved( s ) );
    }

    private static void AssertVisibleChoices( Scenario s, int focused )
    {
        var frame = s.App.Build( );
        var card = frame.Single( node => node.Key.Owner == "shortcut-capture" ).Bounds;
        var chips = frame
            .Where( node => node.Key.Owner == "shortcut-capture:chip" )
            .ToArray( );
        var choice = Assert.Single( chips, node => (( WidgetVisual ) node.Payload).Focused );
        Assert.Equal( focused, choice.Key.Local );
        Assert.Contains( chips, node => (( WidgetVisual ) node.Payload).Label == "+ Add" );
        Assert.All( chips, node =>
        {
            Assert.True( node.Bounds.Width > 0 );
            Assert.True( node.Bounds.Height > 0 );
            Assert.True( card.Contains( node.Bounds.Center ) );
            Assert.InRange( node.Bounds.Left, card.Left, card.Right - node.Bounds.Width );
        } );

        for ( var index = 1; index < chips.Length; index++ )
        {
            Assert.True( chips[index - 1].Bounds.Right < chips[index].Bounds.Left );
        }
    }
}
