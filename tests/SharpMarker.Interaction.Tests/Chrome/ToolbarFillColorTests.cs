using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Choosing the fill from the toolbar: the Fill colour button beside the Fill checkbox, and Shift+click on a quick colour.</summary>
public sealed class ToolbarFillColorTests
{
    [Fact]
    public void TheFillColorButtonIsDimmedUntilFillIsTickedAndTheCheckboxStaysPut( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        var stroke = s.Session.Tools.StyleFor( Tool.Rectangle ).Stroke;

        var off = Visual( s, "toolbar:fill-color" );
        var checkbox = Bounds( s, "toolbar:fill" );

        // Off, the button shows the colour that ticking Fill would use: the last fill chosen, else the outline.
        Assert.False( off.Enabled );
        Assert.Equal( stroke, off.Color );

        Click( s, "toolbar:fill" );

        var on = Visual( s, "toolbar:fill-color" );
        Assert.True( on.Enabled );
        Assert.Equal( s.Session.Tools.StyleFor( Tool.Rectangle )
            .Fill, on.Color );

        Assert.Equal( checkbox, Bounds( s, "toolbar:fill" ) );

        Click( s, "toolbar:fill" );

        Assert.False( Visual( s, "toolbar:fill-color" )
            .Enabled );
    }

    [Fact]
    public void TheFillColorButtonChoosesTheNextFillAndKeepsTheOutline( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        var stroke = s.Session.Tools.StyleFor( Tool.Rectangle ).Stroke;

        Click( s, "toolbar:fill" );
        Click( s, "toolbar:fill-color" );

        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s.Text( "#123456" );

        // The button follows the picker live, and the Color button keeps the outline.
        Assert.Equal( Hex( "#123456" ), Visual( s, "toolbar:fill-color" )
            .Color );

        Assert.Equal( stroke, Visual( s, "toolbar:picker" )
            .Color );

        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        var style = s.Session.Tools.StyleFor( Tool.Rectangle );
        Assert.Equal( Hex( "#123456" ), style.Fill );
        Assert.Equal( stroke, style.Stroke );
        Assert.Equal( Hex( "#123456" ), s.Session.Tools.LastFill );

        s
            .Press( 300, 300 )
            .Move( 500, 450 )
            .Release( );

        var drawn = Assert.Single( s.Scene.Shapes );
        Assert.Equal( Hex( "#123456" ), drawn.Style.Fill );
        Assert.Equal( stroke, drawn.Style.Stroke );
    }

    [Fact]
    public void TheFillColorButtonRecolorsTheSelectedShapesFill( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        Click( s, "toolbar:fill" );
        s
            .Press( 300, 300 )
            .Move( 500, 450 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var shape = Assert.Single( s.Scene.Shapes );
        Assert.Equal( shape.Style.Fill, Visual( s, "toolbar:fill-color" )
            .Color );

        Click( s, "toolbar:fill-color" );
        s
            .Text( "#abcdef" )
            .Key( TestKeys.Enter );

        Assert.Equal( Hex( "#abcdef" ), Assert.Single( s.Scene.Shapes )
            .Style.Fill );
    }

    [Fact]
    public void ShiftClickingAQuickColorFillsWithItAndKeepsTheOutline( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        var stroke = s.Session.Tools.StyleFor( Tool.Rectangle ).Stroke;

        var color = s
            .App.State.StyleLibrary.Palettes[s.App.State.StyleLibrary.ChosenPalette]
            .Colors[2];

        var swatch = Center( s, "toolbar:swatch:2" );
        s
            .Press( swatch.X, swatch.Y, Modifiers.Shift )
            .Release( Modifiers.Shift );

        var style = s.Session.Tools.StyleFor( Tool.Rectangle );
        Assert.Equal( color, style.Fill );
        Assert.Equal( stroke, style.Stroke );
        Assert.True( Visual( s, "toolbar:fill" )
            .Checked );

        Assert.Equal( color, Visual( s, "toolbar:fill-color" )
            .Color );
    }

    [Fact]
    public void WithoutAFillAShiftClickOnAQuickColorPicksTheOutlineAsAClickDoes( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterPenMode );

        var color = s
            .App.State.StyleLibrary.Palettes[s.App.State.StyleLibrary.ChosenPalette]
            .Colors[2];

        var swatch = Center( s, "toolbar:swatch:2" );
        s
            .Press( swatch.X, swatch.Y, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( color, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );
    }

    [Fact]
    public void AQuickColorsTooltipMentionsShiftClickWhereTheToolFills( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterRectangleMode );

        var swatch = Center( s, "toolbar:swatch:1" );
        s
            .Move( swatch.X, swatch.Y )
            .Advance( 300 );

        Assert.Equal( "Green (G) · right-click to change · Shift+click to fill", Visual( s, "toolbar:tooltip" )
            .Label );
    }

    private static void Click( Scenario s, string owner )
    {
        var center = Center( s, owner );
        s
            .Press( center.X, center.Y )
            .Release( );
    }

    private static Point2 Center( Scenario s, string owner ) => Bounds( s, owner ).Center;

    private static Rect2 Bounds( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds;

    private static Rgba Hex( string text )
    {
        if ( !Rgba.TryParseHex( text, out var color ) )
        {
            throw new ArgumentException( text );
        }

        return color;
    }

    private static WidgetVisual Visual( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == owner )
            .Payload );
}
