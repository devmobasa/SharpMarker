using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class QuickColorLabelTests
{
    [Theory]
    [InlineData( null, "Red" )]
    [InlineData( "Accent", "Accent" )]
    public void SwatchTooltipsFollowColourShortcutsChangedFromThePalette( string? label, string caption )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var palette = BuiltInStyles.Palettes[0] with { Labels = label is null ? null : [label] };
        s.App.ConfigureStyles( BuiltInStyles.Presets, [palette] );
        s.Command( CommandNames.EnterPenMode );
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:0" )
            .Bounds.Center;

        s
            .Move( swatch.X, swatch.Y )
            .Advance( 300 );
        Assert.Equal( caption + " (R) · right-click to change", SwatchTooltip( s ) );

        s
            .Key( "Ctrl+K" )
            .Text( "Colour: Red" )
            .Key( "Ctrl+E" )
            .Key( "Ctrl+Alt+J" )
            .Key( "Escape" );

        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( ["Ctrl+Alt+J"], saved.Keybindings[new( CommandIds.StyleSetColorRed )] );
        s.App.Build( );

        s
            .Move( 1800, 900 )
            .Move( swatch.X, swatch.Y )
            .Advance( 300 );

        Assert.Equal( caption + " (Ctrl+Alt+J) · right-click to change", SwatchTooltip( s ) );
    }

    private static string? SwatchTooltip( Scenario s ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == "toolbar:tooltip" ).Payload ).Label;

    [Theory]
    [InlineData( "Labelled" )]
    [InlineData( "Copy" )]
    public void SavingTheChosenPaletteKeepsEveryColourAndLabel( string name )
    {
        var s = Scenario.Start( );
        var palette = new ColorPalette( "Labelled", [.. Enumerable.Repeat( new Rgba( 0, 128, 128 ), 32 )],
            ["Accent", "Same colour, different label", "", "", "", "", "", "", "", "", "", "", "", "", "", "",
                "", "", "", "", "", "", "", "", "Hidden", "", "", "", "", "", "", "Last"] );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [BuiltInStyles.Palettes[0], palette] );
        s.Command( CommandNames.ChoosePalette );

        s
            .Command( CommandNames.SavePalette )
            .Text( name )
            .Key( "Enter" );

        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        var copy = Assert.Single( saved.Palettes, item => item.Name == name );
        Assert.Equal( palette.Colors, copy.Colors );
        Assert.NotNull( copy.Labels );
        Assert.Equal( palette.Labels!.Value, copy.Labels.Value );
        Assert.Equal( palette with { Name = name }, Assert.Single( s.App.State.StyleLibrary.Palettes, item => item.Name == name ) );
        Assert.Equal( name == "Copy" ? 3 : 2, saved.Palettes.Length );
    }

    [Fact]
    public void RecolouringASwatchKeepsItsLabelWhenSaved( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        var palette = BuiltInStyles.Palettes[0] with { Labels = ["Accent", "Keep"] };
        s.App.ConfigureStyles( BuiltInStyles.Presets, [palette] );
        s.Command( CommandNames.EnterPenMode );
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:0" )
            .Bounds.Center;

        s
            .Press( swatch.X, swatch.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right )
            .Text( "#123456" )
            .Key( "Enter" );

        var saved = Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        var recoloured = Assert.Single( saved.Palettes );
        Assert.Equal( new Rgba( 18, 52, 86 ), recoloured.Colors[0] );
        Assert.Equal( ["Accent", "Keep"], recoloured.Labels!.Value );
        var visual = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:0" );

        Assert.Equal( "Accent", Assert.IsType<WidgetVisual>( visual.Payload ).Label );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheResolverUsesUserTextThenTheLocalizedSlotThenNothing( bool chinese )
    {
        ColorCaptionsText text = chinese ? new SimplifiedChineseColorCaptionsText( ) : new EnglishColorCaptionsText( );
        var palette = new ColorPalette( "Deck", [.. Enumerable.Repeat( new Rgba( 0, 128, 128 ), 9 )], ["  My accent  ", " "] );
        var expected = chinese
            ? new[] { "红色", "绿色", "蓝色", "黄色", "橙色", "粉色", "白色", "黑色" }
            : new[] { "Red", "Green", "Blue", "Yellow", "Orange", "Pink", "White", "Black" };
        Assert.Equal( "My accent", QuickColorLabels.Resolve( palette, 0, text ) );
        for ( var slot = 0; slot < expected.Length; slot++ )
        {
            Assert.Equal( expected[slot], QuickColorLabels.Resolve( palette with { Labels = null }, slot, text ) );
        }

        Assert.Equal( expected[1], QuickColorLabels.Resolve( palette, 1, text ) );
        Assert.Null( QuickColorLabels.Resolve( palette, 8, text ) );
        var extraLabel = palette with { Labels = ["", "", "", "", "", "", "", "", "Extra"] };
        Assert.Equal( "Extra", QuickColorLabels.Resolve( extraLabel, 8, text ) );
    }

    [Fact]
    public void ToolbarPickerAndRadialSwatchesExposeTheUserLabel( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [BuiltInStyles.Palettes[0] with { Labels = ["Accent"] }] );
        s.Command( CommandNames.EnterPenMode );
        var swatch = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:swatch:0" );
        Assert.Equal( "Accent", Assert.IsType<WidgetVisual>( swatch.Payload ).Label );
        s.Move( swatch.Bounds.Center.X, swatch.Bounds.Center.Y ).Advance( 300 );
        var tooltip = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:tooltip" );
        Assert.Equal( "Accent (R) · right-click to change", Assert.IsType<WidgetVisual>( tooltip.Payload ).Label );

        var pickerButton = s.App.Build( ).Single( node => node.Key.Owner == "toolbar:picker" ).Bounds.Center;
        s.Press( pickerButton.X, pickerButton.Y ).Release( );
        var picker = s.App.Build( ).Single( node => node.Key.Owner == "picker:palette:0" );
        Assert.Equal( "Accent", Assert.IsType<WidgetVisual>( picker.Payload ).Label );
        s.App.ConfigureStyles( BuiltInStyles.Presets, [BuiltInStyles.Palettes[0] with { Labels = ["Renamed"] }] );
        picker = s.App.Build( ).Single( node => node.Key.Owner == "picker:palette:0" );
        Assert.Equal( "Renamed", Assert.IsType<WidgetVisual>( picker.Payload ).Label );
        s.Key( "Escape" ).Command( CommandNames.ToggleRadialMenu );
        var radial = s.App.Build( ).Select( node => node.Payload ).OfType<RadialMenuVisual>( ).Single( );
        Assert.Equal( "Renamed", radial.Colors[0].Label );
        Assert.Equal( "Green", radial.Colors[1].Label );
    }
}
