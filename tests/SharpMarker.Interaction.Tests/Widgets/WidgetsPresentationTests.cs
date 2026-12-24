using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class WidgetsPresentationTests
{
    [Theory]
    [InlineData( "label", "", 1f )]
    [InlineData( "sides", "", 1f )]
    [InlineData( "bend", "%", 100f )]
    [InlineData( "strength", "", 1f )]
    public void NumericControlsUsePropertyUnitsInsteadOfLabellingEveryNumberAsPixels( string property, string unit, float multiplier )
    {
        var slider = new Slider( property, property, 0, -180, 180 );
        Assert.Equal( unit, slider.Unit );
        Assert.Equal( multiplier, slider.DisplayScale );
    }

    [Fact]
    public void RotationEntryAcceptsAUnicodeMinusAndAppliesANegativeAngle( )
    {
        var session = Session.Create( );
        var rectangle = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 250 ), 0 ),
            Size = new( 80, 40 ),
            Style = session.Tools.StyleFor( Tool.Rectangle )
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [rectangle] }] } };
        var s = Scenario
            .Start( session: session )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "rotation-entry", new Slider( "angle", "rotation", 0, -180, 180 ),
            new( 200, 100, 436, 140 ) ) );

        s
            .Press( 420, 110 )
            .Release( )
            .Text( "−90", 1 )
            .Key( TestKeys.Enter );

        Assert.InRange( s.Scene.Shapes[0].Placement.Rotation, -MathF.PI / 2 - .001f, -MathF.PI / 2 + .001f );
    }

    [Fact]
    public void WidgetDisplayDataRetainsCheckedColorAndTextForPainting( )
    {
        var s = Scenario.Start( );
        var color = new Rgba( 12, 34, 56, 78 );
        var root = new Row( "root", [
            new Toggle( "toggle", "toggle_status_bar", true ), new Swatch( "swatch", color ),
            new TextField( "entry", "draft" ), new Tooltip( "tip", "explanation" )
        ] );

        s.App.State.Surfaces.Push( new WidgetSurface( s.App.Widgets, "payload", root, new( 200, 100, 600, 140 ) ) );
        var nodes = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "payload:", StringComparison.Ordinal ) )
            .ToDictionary( node => node.Key.Owner, node => Assert.IsType<WidgetVisual>( node.Payload ) );

        Assert.True( nodes["payload:toggle"].Checked );
        Assert.Equal( color, nodes["payload:swatch"].Color );
        Assert.Equal( "draft", nodes["payload:entry"].Label );
        Assert.Equal( "explanation", nodes["payload:tip"].Label );
    }

    [Fact]
    public void DisabledButtonsStayVisibleAndExplainRefusalWithoutTakingKeyboardFocus( )
    {
        var s = Scenario.Start( );
        var undo = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:edit.undo" );

        var visual = Assert.IsType<WidgetVisual>( undo.Payload );
        Assert.False( visual.Enabled );
        s
            .Move( undo.Bounds.Center.X, undo.Bounds.Center.Y )
            .Advance( 250 );

        var tooltip = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Single( item => item.Kind == WidgetKind.Tooltip );

        Assert.Equal( "Nothing to undo", tooltip.Label );
        s
            .Press( undo.Bounds.Center.X, undo.Bounds.Center.Y )
            .Release( );

        Assert.Equal( "Nothing to undo", s.App.State.Notices.Text );
        Assert.Equal( 0, s.UndoCount );
        Assert.False( s.App.Router.AcceptsText );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void CurvesPutUsefulRangeInFirstHalfAndInverseKnobDoesNotJump( )
    {
        var width = new Slider( "w", "width", 10, 1, 50, SliderCurve.Width );
        var text = new Slider( "t", "fontSize", 48, 8, 200, SliderCurve.TextSize );
        Assert.Equal( 10, width.At( 0.5f ) );
        Assert.Equal( 48, text.At( 0.5f ) );
        Assert.Equal( new float[] { 5, 10, 20 }, width.Ticks );
        Assert.Equal( 0.5f, width.Fraction( 10 ), 4 );
        var s = Scenario.Start( );
        var surface = new WidgetSurface( s.App.Widgets, "slider-test", width, new( 200, 100, 436, 140 ) );
        s.App.State.Surfaces.Push( surface );
        s
            .Press( 318, 127 )
            .Release( );

        Assert.Equal( 10, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        s
            .Press( 318, 127 )
            .Move( 400, 127 )
            .Release( );

        Assert.True( s.Session.Tools.StyleFor( Tool.Pen )
                         .Width >
                     30 );
    }

    [Fact]
    public void SliderEscapeDuringTypingCancelsStyleBeforeTextAndReleaseCannotCommitIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        var surface = new WidgetSurface( s.App.Widgets, "slider-test", new Slider( "size", "fontSize", 20, 8, 200, SliderCurve.TextSize ),
            new( 200, 100, 436, 140 ) );

        s.App.State.Surfaces.Push( surface );
        s
            .Press( 280, 120 )
            .Move( 390, 120 )
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 20, (( TextShape ) Assert.Single( s.App.State.Preview!.Shapes )).TextStyle.Size );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void NumberEntryAcceptsExactValueAndWheelUsesSliderSpecificSteps( )
    {
        var s = Scenario.Start( );
        var surface = new WidgetSurface( s.App.Widgets, "slider-test", new Slider( "size", "fontSize", 20, 8, 200, SliderCurve.TextSize ) { WheelStep = 2 },
            new( 200, 100, 436, 140 ) );

        s.App.State.Surfaces.Push( surface );
        s
            .Press( 420, 120 )
            .Release( )
            .Text( "37.5", 2 )
            .Key( TestKeys.Enter );

        Assert.Equal( 37.5f, s.Session.Tools.Text.Size );
        surface.Arrange( new Slider( "size", "fontSize", 37.5f, 8, 200, SliderCurve.TextSize ) { WheelStep = 2 }, new( 200, 100, 436, 140 ) );
        s
            .Move( 300, 120 )
            .Scroll( 1 );

        Assert.Equal( 39.5f, s.Session.Tools.Text.Size );
        Assert.False( s.App.Router.AcceptsText );
    }

    [Fact]
    public void TooltipDeadlineFollowOnClickAndKeyboardUseMonotonicTime( )
    {
        var time = new ManualTimeProvider( );
        var state = new TooltipState( new( time ) );
        state.Hover( "one", "first" );
        Assert.Null( state.Visible );
        time.Advance( TimeSpan.FromMilliseconds( 249 ) );
        state.Tick( time.GetTimestamp( ) );
        Assert.Null( state.Visible );
        time.Advance( TimeSpan.FromMilliseconds( 1 ) );
        state.Tick( time.GetTimestamp( ) );
        Assert.Equal( "first", state.Visible );
        state.Hover( "two", "next" );
        Assert.Equal( "next", state.Visible );
        state.Click( );
        Assert.Null( state.Visible );
        state.Hover( "one", "keyboard", true );
        Assert.Equal( "keyboard", state.Visible );
        Assert.Null( state.NextDeadline );
    }

    [Fact]
    public void LayoutHitTestingFocusAndPopoverStayWithinViewport( )
    {
        var s = Scenario.Start( );
        var root = new Row( "root", [
            new Button( "one", "enter_pen_mode" ),
            new Column( "column", [new Button( "two", "enter_line_mode" ), new Toggle( "three", "toggle_status_bar", false )] )
        ] );

        var surface = new WidgetSurface( s.App.Widgets, "widgets", root, new( 200, 100, 400, 200 ) );
        s.App.State.Surfaces.Push( surface );
        Assert.Equal( "two", surface.Layout.Hit( new( 350, 120 ) )!.Widget.Id );
        surface.FocusFirst( );
        s
            .Key( TestKeys.Tab )
            .Key( TestKeys.Enter );

        Assert.Equal( Tool.Line, s.Session.Tools.CurrentTool );
        Assert.Equal( new Rect2( 200, 92, 400, 172 ), Popover.Anchor( new( 350, 180, 400, 200 ), new( 200, 80 ), new( 400, 200 ) ) );
    }

    [Fact]
    public void LaserSpotlightAreExclusiveDoNotDrawAndSelectTurnsThemOff( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleLaserPointer )
            .Move( 300, 300 )
            .Press( 300, 300 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        var visuals = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .ToArray( );

        // As Wayscriber's, a click leaves a dot of fading ink under the pointer's dot.
        var laser = Assert.Single( visuals, visual => visual.Kind != PresentationKind.LaserInk );
        Assert.Single( Assert.Single( visuals, visual => visual.Kind == PresentationKind.LaserInk ).Ink );
        Assert.Equal( 10, laser.Radius );
        s.Command( CommandNames.ToggleSpotlight );
        var spotlight = Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );

        Assert.Equal( 180, spotlight.Radius );
        Assert.Equal( 160 / 255f, spotlight.Opacity );
        s.Command( CommandNames.EnterSelectMode );
        Assert.Empty( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );
    }

    [Fact]
    public void LaserTrailIsBoundedAndItsLifetimeFreezesBehindModalInput( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleLaserPointer );

        for ( var i = 0; i < 20; i++ )
        {
            s.Move( 300 + i * 10, 300 );
        }

        var laser = Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );

        Assert.Equal( 8, laser.Trail.Length );
        Assert.Equal( new Point2( 420, 300 ), laser.Trail[0] );
        s.Command( CommandNames.OpenCommandPalette );
        s.App.Build( );
        s.Advance( 1000 );
        Assert.Equal( laser.Trail, Assert.Single( s
                .App.Build( )
                .Select( node => node.Payload )
                .OfType<PresentationVisual>( ) )
            .Trail );

        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        s.App.Build( );
        s.Advance( 151 );
        Assert.Empty( Assert.Single( s
                .App.Build( )
                .Select( node => node.Payload )
                .OfType<PresentationVisual>( ) )
            .Trail );

        Assert.Null( s.App.NextDelay( ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void PulsesHaveBoundedLifetimeAndFreezeWithoutPollingBehindModalInput( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleClickHighlights );

        for ( var index = 0; index < 6; index++ )
        {
            s
                .Press( 200 + index * 30, 200 )
                .Release( );
        }

        Assert.Equal( 4, s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Count( ) );

        s.Advance( 250 );
        var pulse = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .First( );

        Assert.Equal( 30, pulse.Radius );
        s.Command( CommandNames.OpenCommandPalette );
        s.App.Build( );
        s.Advance( 1000 );
        Assert.Equal( 30, s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .First( )
            .Radius );

        s.Key( TestKeys.Escape );
        s.App.Build( );
        s.Advance( 251 );
        Assert.Empty( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );

        Assert.Equal( 6, s.UndoCount );
    }

    [Fact]
    public void ToolbarDisplayKeyboardAndResponsivePreferencesAreStateOnly( )
    {
        var s = Scenario.Start( );
        s.Key( "Ctrl+F9" );
        Assert.Equal( ToolbarDisplay.Micro, s.App.State.Toolbar.Display );
        s.Key( "Ctrl+F9" );
        Assert.Equal( ToolbarDisplay.Hidden, s.App.State.Toolbar.Display );
        s.Key( TestKeys.ShiftF8 );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        s.Key( TestKeys.Escape );
        s.App.ConfigureToolbar( s.App.State.Toolbar with { Pinned = true, Layout = ToolbarLayout.Simple } );
        Assert.True( s.App.State.Toolbar.Pinned );
        s.App.ResizeViewport( new( 63, 123 ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) );
    }

    [Fact]
    public void PickerWheelOutsideDoesNotChangeCanvasAndEscapeRestoresSavedStyle( )
    {
        var s = Scenario.Start( );
        var tools = s.Session.Tools;
        s.App.OpenColorPicker( );
        s
            .Text( "#123", 7 )
            .Move( 10, 550 )
            .Scroll( 8 );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( new Rgba( 17, 34, 51 ), s.App.State.PreviewTools!.StyleFor( Tool.Pen )
            .Stroke );

        s.Key( TestKeys.Escape );
        Assert.Same( tools, s.Session.Tools );
        Assert.Null( s.App.State.PreviewTools );
        s.App.OpenColorPicker( );
        s
            .Text( "3584E4", 7 )
            .Key( TestKeys.Enter );

        Assert.Equal( new Rgba( 53, 132, 228 ), s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Single( s.Session.RecentColors );
    }

    [Fact]
    public void SliderCurvesRemainFiniteForNarrowAndFixedConfiguredRanges( )
    {
        var narrow = new Slider( "width", "width", 3, 1, 5, SliderCurve.Width );
        var fixedRange = new Slider( "width", "width", 12, 12, 12, SliderCurve.Width );
        Assert.Equal( 3, narrow.At( 0.5f ) );
        Assert.Equal( 12, fixedRange.At( 0.5f ) );
        Assert.Equal( 0, fixedRange.Fraction( 12 ) );
    }

    [Fact]
    public void OpacityValueEntryUsesPercentAndDisplayListCarriesKnobGeometry( )
    {
        var s = Scenario.Start( );
        var surface = new WidgetSurface( s.App.Widgets, "percent", new Slider( "opacity", "opacity", 1, 0, 1 ) { Snap = 0.01f, WheelStep = 0.05f },
            new( 200, 100, 436, 140 ) );

        s.App.State.Surfaces.Push( surface );
        s
            .Press( 420, 120 )
            .Release( )
            .Text( "35%", 3 )
            .Key( TestKeys.Enter );

        Assert.Equal( 0.35f, s.Session.Tools.StyleFor( Tool.Pen )
            .Opacity );

        var slider = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .First( visual => visual.Slider is not null );

        Assert.NotNull( slider.Slider );
        Assert.True( float.IsFinite( slider.Slider.Fraction ) );
    }
}
