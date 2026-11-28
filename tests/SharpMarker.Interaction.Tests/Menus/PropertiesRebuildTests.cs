using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Properties keep their rows until the session, selection, tools or chrome revision changes. An edit made in them, a command, a palette
/// installed from Settings and a quick colour recoloured in its picker each show in open Properties at the next frame. A palette preview
/// and a language swap close them, and a configuration reload changes nothing they show.
/// </summary>
public sealed class PropertiesRebuildTests
{
    private static readonly Rgba Teal = new( 0, 128, 128 );

    [Fact]
    public void AnEditThatRecoloursTheSelectionShowsItsColour( )
    {
        var s = Open( );
        var before = Color( s, "properties:stroke" );

        Click( s, "properties:color:2" );

        Assert.NotEqual( before, Color( s, "properties:stroke" ) );
    }

    [Fact]
    public void ACommandThatChoosesAnotherPaletteShowsItsColours( )
    {
        var s = Open( );
        var before = Chips( s );

        s.Command( CommandNames.ChoosePalette );

        Assert.NotEqual( before, Chips( s ) );
    }

    [Fact]
    public void APaletteChangedInSettingsWhilePropertiesAreOpenShowsInThem( )
    {
        var s = Open( );
        Assert.NotEqual( Teal, Swatch( s ) );

        s.App.ConfigureStyles( BuiltInStyles.Presets, [new( "Deck", [Teal] )] );

        Assert.Equal( Teal, Swatch( s ) );
    }

    [Fact]
    public void AQuickColourRecolouredWhilePropertiesAreOpenShowsInThem( )
    {
        var s = Open( );
        Assert.NotEqual( Teal, Swatch( s ) );

        RightClick( s, "toolbar:swatch:0" );
        s
            .Text( "#008080" )
            .Key( TestKeys.Enter );

        Assert.Contains( "properties", s.Surfaces );
        Assert.Equal( Teal, Swatch( s ) );
    }

    /// <summary>Properties open on the first of two rectangles.</summary>
    private static Scenario Open( )
    {
        var s = ContextSurfaceTests.TwoRectangles( );
        ContextSurfaceTests.RightClick( s, new( 100, 140 ) );
        Assert.Contains( "properties", s.Surfaces );

        return s;
    }

    private static Rgba? Swatch( Scenario s ) => Color( s, "properties:color:0" );

    private static Rgba? Color( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner ).Payload ).Color;

    /// <summary>How many quick colours the open Properties show.</summary>
    private static int Chips( Scenario s ) => s
        .App.Build( )
        .Count( node => node.Key.Owner.StartsWith( "properties:color:", StringComparison.Ordinal ) );

    private static DisplayNode Node( Scenario s, string owner ) => s.App.Build( ).Single( node => node.Key.Owner == owner );

    private static void Click( Scenario s, string owner )
    {
        var center = Node( s, owner ).Bounds.Center;
        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static void RightClick( Scenario s, string owner )
    {
        var center = Node( s, owner ).Bounds.Center;
        s
            .Press( center.X, center.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );
    }
}
