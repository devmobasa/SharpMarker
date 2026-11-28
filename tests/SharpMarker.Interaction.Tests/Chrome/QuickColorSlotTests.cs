using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The colour keys choose the slots of the quick colours shown, as Wayscriber's quick-colour actions do: R, G, B, Y, O, P, W and K the
/// palette's first eight colours, with the shipped colour past the end of a shorter palette, and Default in a swatch's picker.
/// </summary>
public sealed class QuickColorSlotTests
{
    private static readonly Rgba Teal = new( 0, 128, 128 );

    [Fact]
    public void AColourKeyChoosesItsSlotOfThePaletteShown( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Deck", BuiltInStyles.Palettes[0].Colors.SetItem( 2, Teal ) )] );

        s.PressDefaultKey( CommandNames.SetColorBlue, "B" );

        Assert.Equal( Teal, PenColor( s ) );
    }

    [Theory]
    [InlineData( CommandNames.SetColorYellow, "Y", 255, 214, 10 )]
    [InlineData( CommandNames.SetColorWhite, "W", 255, 255, 255 )]
    [InlineData( CommandNames.SetColorBlack, "K", 0, 0, 0 )]
    public void KeysPastTheEndOfAShorterPaletteKeepTheirShippedColours( string command, string key, byte r, byte g, byte b )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Two", [Teal, Teal] )] );

        s.PressDefaultKey( CommandNames.SetColorGreen, "G" );

        Assert.Equal( Teal, PenColor( s ) );

        s.PressDefaultKey( command, key );

        Assert.Equal( new Rgba( r, g, b ), PenColor( s ) );
    }

    /// <summary>The overlay reloads <c>styles.json</c> while it runs; the keys follow the palette it reloads.</summary>
    [Fact]
    public void AReloadedPaletteRecoloursItsKeys( )
    {
        var s = Scenario.Start( );
        s.PressDefaultKey( CommandNames.SetColorRed, "R" );

        Assert.Equal( new Rgba( 255, 64, 64 ), PenColor( s ) );

        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Deck", BuiltInStyles.Palettes[0].Colors.SetItem( 0, Teal ) )] );
        s.PressDefaultKey( CommandNames.SetColorRed, "R" );

        Assert.Equal( Teal, PenColor( s ) );
    }

    [Fact]
    public void TheKeysFollowThePaletteChosenInTheOverlay( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [BuiltInStyles.Palettes[0], new( "Deck", [Teal] )] );

        s
            .PressDefaultKey( CommandNames.ChoosePalette, "Ctrl+Alt+Shift+C" )
            .PressDefaultKey( CommandNames.SetColorRed, "R" );

        Assert.Equal( Teal, PenColor( s ) );
    }

    /// <summary>As in Wayscriber, R still chooses the red slot after it is pointed at another colour; the drawing colour stays.</summary>
    [Fact]
    public void ARecolouredSwatchRecoloursItsKey( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var before = PenColor( s );
        RightClick( s, "toolbar:swatch:0" );
        s
            .Text( "#008080" )
            .Key( TestKeys.Enter );

        Assert.Equal( before, PenColor( s ) );

        s.PressDefaultKey( CommandNames.SetColorRed, "R" );

        Assert.Equal( Teal, PenColor( s ) );
    }

    [Fact]
    public void DefaultInTheSwatchPickerLoadsTheShippedColourAndDoneKeepsIt( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Deck", [Teal, Teal] )] );
        s.Command( CommandNames.EnterPenMode );
        RightClick( s, "toolbar:swatch:1" );

        Click( s, "picker:default" );

        Assert.Equal( new Rgba( 67, 217, 81 ), s
            .App.State.StyleLibrary.Palettes[0]
            .Colors[1] );

        Assert.DoesNotContain( s.Effects, effect => effect is SaveStyleLibrary );

        Click( s, "picker:done" );

        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        Assert.Equal( [Teal, new Rgba( 67, 217, 81 )], saved
            .Palettes[0]
            .Colors );
    }

    [Fact]
    public void RevertAfterDefaultPutsTheSwatchBack( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Deck", [Teal] )] );
        s.Command( CommandNames.EnterPenMode );
        RightClick( s, "toolbar:swatch:0" );

        Click( s, "picker:default" );
        Click( s, "picker:revert" );

        Assert.Equal( [Teal], s
            .App.State.StyleLibrary.Palettes[0]
            .Colors );

        Assert.DoesNotContain( s.Effects, effect => effect is SaveStyleLibrary );
    }

    /// <summary>A colour past the eighth was added by hand and has no shipped colour, so its picker has no Default.</summary>
    [Fact]
    public void ThePickerOffersDefaultOnlyForTheEightKeyedSlots( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Nine", [.. Enumerable.Repeat( Teal, 9 )] )] );
        s.Command( CommandNames.EnterPenMode );

        RightClick( s, "toolbar:swatch:8" );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "picker:default" );

        s.Key( TestKeys.Escape );
        RightClick( s, "toolbar:swatch:7" );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "picker:default" );
    }

    [Fact]
    public void TheToolbarShowsTheFirstTwentyFourQuickColours( )
    {
        var s = Scenario.Start( size: new( 3840, 1080 ) );
        var colors = Enumerable
            .Range( 0, 30 )
            .Select( index => new Rgba( ( byte ) (index * 8), 64, 64 ) );

        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Thirty", [.. colors] )] );
        s.Command( CommandNames.EnterPenMode );

        var swatches = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:swatch:", StringComparison.Ordinal ) )
            .Select( node => node.Key.Owner )
            .ToArray( );

        Assert.Equal( 24, swatches.Length );
        Assert.Contains( "toolbar:swatch:23", swatches );
    }

    private static Rgba PenColor( Scenario s ) => s.Session.Tools.StyleFor( Tool.Pen ).Stroke;

    private static void RightClick( Scenario s, string owner )
    {
        var center = Center( s, owner );
        s
            .Press( center.X, center.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );
    }

    private static void Click( Scenario s, string owner )
    {
        var center = Center( s, owner );
        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static Point2 Center( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds.Center;
}
