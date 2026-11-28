using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DefaultToolStyleTests
{
    [Fact]
    public void BuiltInPaletteUsesNamedRed( )
    {
        var s = Scenario.Start( session: Session.Create( ) );
        Assert.Equal( new Rgba( 255, 64, 64 ), s
            .App.State.StyleLibrary.Palettes[0]
            .Colors[0] );
    }

    [Fact]
    public void DefaultCalloutIsAFilledTwoPixelBadgeAndPresetsRemainSelectable( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 300, 300 )
            .Release( );

        var shape = Assert.IsType<CalloutShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new Rgba( 255, 64, 64 ), shape.Style.Fill );
        Assert.Equal( 2, shape.Style.Width );
        var preset = s.App.State.StyleLibrary.Presets[0];
        s
            .Command( CommandNames.ChooseStylePreset, preset.Id )
            .Press( 400, 300 )
            .Release( );

        var chosen = Assert.IsType<CalloutShape>( s.Scene.Shapes[^1] );
        Assert.Equal( preset.Style.Fill, chosen.Style.Fill );
        Assert.Equal( preset.Style.Stroke, chosen.Style.Stroke );
        Assert.Equal( preset.Style.Width, chosen.Style.Width );
    }

    [Fact]
    public void PresetCalloutRetainsWidthAndFillAndZoomedArrowsPanInSelect( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.SetDrawingThickness, 13f )
            .Command( CommandNames.SetDrawingFill, new Rgba( 10, 20, 30 ) )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 250, 250 )
            .Release( );

        var callout = Assert.IsType<CalloutShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 13, callout.Style.Width );
        Assert.Equal( new Rgba( 10, 20, 30 ), callout.Style.Fill );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Move( 400, 300 )
            .Command( CommandNames.ZoomIn );

        var origin = callout.Placement.Origin;
        var pan = s.App.State.Viewport.Pan;
        s.Key( TestKeys.Right );
        Assert.NotEqual( pan, s.App.State.Viewport.Pan );
        Assert.Equal( origin, Assert.Single( s.Scene.Shapes )
            .Placement.Origin );
    }
}
