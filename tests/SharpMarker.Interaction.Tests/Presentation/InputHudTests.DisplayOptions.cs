using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed partial class InputHudTests
{
    [Theory]
    [InlineData( 0xffe1u, "Shift", Modifiers.Shift )]
    [InlineData( 0xffe2u, "Shift", Modifiers.Shift )]
    [InlineData( 0xffe3u, "Ctrl", Modifiers.Ctrl )]
    [InlineData( 0xffe4u, "Ctrl", Modifiers.Ctrl )]
    [InlineData( 0xffe9u, "Alt", Modifiers.Alt )]
    [InlineData( 0xffeau, "Alt", Modifiers.Alt )]
    [InlineData( 0xffebu, "Super", Modifiers.Super )]
    [InlineData( 0xffecu, "Super", Modifiers.Super )]
    public void BareModifiersShowOnceWithoutTheirOwnPrefixAndFollowLiveReload( uint key, string label, Modifiers mods )
    {
        var s = On( );
        var input = new KeyEvent( 0, ( KeyCode ) key, "", true, false, mods );
        s.Send( input );
        Assert.Empty( Labels( s ) );

        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { Enabled = true, ShowBareModifiers = true } } );
        s.Send( input );
        s.Send( input with { Pressed = false } );
        s.Key( "Ctrl+F12" );
        Assert.Equal( [label, "Ctrl+F12"], Labels( s ) );

        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { Enabled = true, ShowBareModifiers = false } } );
        s.Send( input );
        Assert.Equal( [label, "Ctrl+F12"], Labels( s ) );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1000 )]
    [InlineData( 5000 )]
    public void AReloadChangesTheFadeOfAnExistingChipIncludingImmediateRemoval( int fade )
    {
        var s = On( ).Key( TestKeys.F12 );
        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { Enabled = true, FadeMs = fade } } );
        s.Advance( 1600 );
        if ( fade == 0 )
        {
            Assert.Empty( Chips( s ) );
            Assert.Null( s.App.NextDelay( ) );

            return;
        }

        Assert.Equal( 1, Assert.Single( Chips( s ) ).Opacity );
        s.Advance( fade / 2 );
        Assert.InRange( Assert.Single( Chips( s ) ).Opacity, 0.49f, 0.51f );
        Assert.NotNull( s.App.NextDelay( ) );
        s.Advance( fade / 2 );
        Assert.Empty( Chips( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Theory]
    [InlineData( 6 )]
    [InlineData( 24 )]
    [InlineData( 72 )]
    public void ReloadedFontSizesResizeExistingChipsAndKeepThemInsideTheOutput( float size )
    {
        var s = On( ).Key( "Ctrl+F12" );
        var original = HudNode( s ).Bounds;
        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { Enabled = true, FontSize = size } } );
        var node = HudNode( s );

        Assert.Equal( size, Assert.IsType<ChipVisual>( node.Payload ).FontSize );
        Assert.Equal( size > 13, node.Bounds.Width > original.Width );
        Assert.InRange( node.Bounds.Top, 0, s.App.State.Viewport.Size.Height - node.Bounds.Height );
        Assert.InRange( node.Bounds.Right, 0, s.App.State.Viewport.Size.Width );
        if ( size > 13 )
        {
            Assert.True( node.Bounds.Height > original.Height );
        }
    }

    [Fact]
    public void LargeChipsStepAsideWhenTheOutputCannotFitTheirHeight( )
    {
        var config = Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true, FontSize = 72 } } );
        var s = Scenario.Start( config, size: new( 800, 100 ) ).Key( TestKeys.F12 );

        Assert.Empty( Chips( s ) );
    }

    private static DisplayNode HudNode( Scenario s ) =>
        Assert.Single( s.App.Build( ).Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ) );

    [Theory]
    [InlineData( TestKeys.Space )]
    [InlineData( TestKeys.Enter )]
    public void TheSettingsHudToggleCanBeReachedInBothTabDirectionsAndActivated( string activation )
    {
        var s = ToolbarGridSupport.Open( TokenNames.Settings );
        ToolbarGridSupport.FocusByTab( s, "present.toggle-input-hud" );
        s.Key( TestKeys.ShiftTab );
        Assert.NotEqual( "present.toggle-input-hud", ToolbarGridSupport.Focused( s ) );
        s.Key( TestKeys.Tab );
        Assert.Equal( "present.toggle-input-hud", ToolbarGridSupport.Focused( s ) );
        s.Key( activation );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        s.Key( TestKeys.F12 );

        Assert.Equal( ["F12"], Labels( s ) );
    }
}
