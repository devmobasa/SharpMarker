using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SliderValueEditingTests
{
    [Fact]
    public void SliderDrawsRawRatioAndWheelDoesNotCancelTheDrag( )
    {
        var s = Scenario.Start( );
        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "slider", new Slider( "width", "width", 6, 1, 50, SliderCurve.Width ),
            new( 200, 100, 436, 140 ) ) );

        s
            .Press( 220, 127 )
            .Move( 243, 127 )
            .Scroll( 1 );

        var node = s
            .App.Build( )
            .Single( node => node.Key.Owner == "slider:width" );

        Assert.Equal( 35f / 220, Assert.IsType<WidgetVisual>( node.Payload )
            .Slider!.Fraction, 4 );

        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Move( 400, 127 )
            .Release( );

        Assert.True( s.Session.Tools.StyleFor( Tool.Pen )
                         .Width >
                     20 );
    }

    [Fact]
    public void ValueEntryStartsEmptyFiltersInputClampsAndCommitsOutside( )
    {
        var s = Scenario.Start( );
        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "slider", new Slider( "width", "width", 6, 1, 50, SliderCurve.Width ),
            new( 200, 100, 436, 140 ) ) );

        s
            .Press( 420, 120 )
            .Release( );

        Assert.Equal( "", Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "slider:entry" )
                .Payload )
            .Label );

        s.Text( "99999bad9.9" );
        Assert.Equal( "999999", Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "slider:entry" )
                .Payload )
            .Label );

        s
            .Press( 700, 400 )
            .Release( );

        Assert.Equal( 50, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.False( s.App.Router.AcceptsText );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ValueEntryEditsTheValueInPlaceAndShowsTheCurrentValueUntilTyping( )
    {
        var s = Scenario.Start( );
        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "slider", new Slider( "opacity", "opacity", 0.5f, 0, 1 ), new( 200, 100, 436, 140 ) ) );
        var slider = s
            .App.Build( )
            .Single( node => node.Key.Owner == "slider:opacity" ).Bounds;

        var value = Slider.Entry( slider, inline: false );
        s
            .Press( value.Center.X, value.Center.Y )
            .Release( );

        var entry = s
            .App.Build( )
            .Single( node => node.Key.Owner == "slider:entry" );

        var field = Assert.IsType<WidgetVisual>( entry.Payload );
        Assert.Equal( value, entry.Bounds );
        Assert.Equal( (WidgetKind.ValueField, "", "50%"), (field.Kind, field.Label, field.Detail) );
        Assert.Equal( value, s.App.Router.TextInput!.CursorRect );

        s.Text( "75" );
        field = Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "slider:entry" )
            .Payload );

        Assert.Equal( ("75", "50%"), (field.Label, field.Detail) );
    }

    [Fact]
    public void RefusedSliderReleaseRestoresHover( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode );

        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "slider", new Slider( "width", "width", 6, 1, 50 ) { Hint = "Width" },
            new( 200, 100, 436, 140 ) ) );

        s
            .Press( 230, 120 )
            .Release( )
            .Move( 700, 400 )
            .Move( 240, 120 )
            .Advance( 250 );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "slider:tooltip" );
    }

    [Fact]
    public void SliderCurveKeepsSmallRangesLinearAndClampsExponent( )
    {
        Assert.Equal( 7, new Slider( "w", "width", 1, 1, 12, SliderCurve.Width ).At( 0.5f ) );
        Assert.Equal( 0.5f, new Slider( "w", "width", 0.5f, 0.5f, 96, SliderCurve.Width ).At( 0 ) );
        var wide = new Slider( "w", "width", 1, 1, 1000, SliderCurve.Width );
        Assert.Equal( 126, wide.At( 0.5f ) );
    }

    [Fact]
    public void NoChangeSliderCommitClearsPreviewAndNextDragWorks( )
    {
        var s = PanelScenario.Selected( )
            .Command( CommandNames.OpenSelectionProperties );

        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:width" );

        var slider = Assert.IsType<WidgetVisual>( width.Payload ).Slider!;

        var track = Slider.Track( width.Bounds, slider.Inline );
        var x = track.Left + slider.Fraction * track.Width;
        var history = s.UndoCount;
        s
            .Press( x, track.Top )
            .Release( );

        Assert.False( s.App.State.HasPreview );
        Assert.Null( s.App.State.Notices.Text );
        Assert.Equal( history, s.UndoCount );
        s
            .Press( x, track.Top )
            .Move( x + 30, track.Top );

        Assert.NotEqual( s.Scene.Shapes[0].Style.Width, s.App.State.Preview!.Shapes[0].Style.Width );
        s
            .Release( )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
    }

    [Fact]
    public void ClickingTheSliderEntryGapDoesNotSetMaximum( )
    {
        var app = Scenario.Start( );
        var width = app
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:width" );

        var track = Slider.CompactTrack( width.Bounds );
        var before = app.Session.Tools.StyleFor( Tool.Pen ).Width;

        app
            .Press( Slider.CompactEntry( width.Bounds )
                        .Left -
                    2, track.Top )
            .Release( );

        Assert.True( app.App.Router.AcceptsText );
        app.Key( TestKeys.Enter );
        Assert.False( app.App.Router.AcceptsText );
        Assert.Equal( before, app.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.False( app.App.State.HasPreview );

        app
            .Press( track.Right, track.Top )
            .Release( );

        Assert.False( app.App.Router.AcceptsText );
        Assert.Equal( 50, app.Session.Tools.StyleFor( Tool.Pen )
            .Width );
    }

    [Fact]
    public void EmptyValueEntryEnterCancelsPreviewAndTextOwnership( )
    {
        var scenario = Scenario.Start( );
        var slider = scenario
            .App.Build( )
            .First( n => n.Payload is WidgetVisual { Kind: WidgetKind.Slider } );

        var entry = Slider.Entry( slider.Bounds );
        scenario
            .Press( entry.Left + 2, entry.Top + 2 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.False( scenario.App.Router.AcceptsText );
        Assert.False( scenario.App.State.HasPreview );
        Assert.Null( scenario.App.State.PreviewTools );
    }

    [Fact]
    public void ToolbarPressFinishesPropertiesNumericEntryBeforeActivatingAnything( )
    {
        var s = PanelScenario
            .Selected( )
            .Command( CommandNames.OpenSelectionProperties );

        var width = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:width" );

        s
            .Press( width.Bounds.Right - 8, width.Bounds.Center.Y )
            .Release( )
            .Text( "12" );

        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip );

        s
            .Press( grip.Bounds.Center.X, grip.Bounds.Center.Y )
            .Release( );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "properties:entry" );
        Assert.Equal( 12, s.Scene.Shapes[0].Style.Width );
    }
}
