using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ToolSelectionTests
{
    [Theory]
    [InlineData( CommandNames.EnterLineMode, Tool.Line )]
    [InlineData( CommandNames.EnterArrowMode, Tool.Arrow )]
    [InlineData( CommandNames.EnterRectangleMode, Tool.Rectangle )]
    [InlineData( CommandNames.EnterEllipseMode, Tool.Ellipse )]
    [InlineData( CommandNames.EnterPenMode, Tool.Pen )]
    public void FiveDrawingToolsAreStickyAndTabIsAHeldEllipseOverride( string command, Tool tool )
    {
        var s = Scenario
            .Start( )
            .Command( command )
            .Command( command );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        s
            .Key( TestKeys.Tab )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( )
            .Key( TestKeys.Tab, false );

        Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode, "T" )]
    [InlineData( CommandNames.EnterCalloutMode, "C" )]
    [InlineData( CommandNames.EnterSelectMode, "V" )]
    [InlineData( CommandNames.EnterObjectEraserMode, "Shift+E" )]
    public void PressingTheKeyOfTheActiveToolAgainReturnsToPen( string command, string key )
    {
        var s = Scenario
            .Start( )
            .Key( key )
            .Key( key, pressed: false );

        Assert.NotEqual( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Contains( s.App.Commands.Bindings( s.App.Commands.Get( command )
            .Id ), binding => binding.Display == key );

        s.Key( key );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void FChoosesThePenAndPressingItAgainKeepsThePen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode );

        Assert.Contains( s.App.Commands.Bindings( s.App.Commands.Get( CommandNames.EnterPenMode )
            .Id ), binding => binding.Display == "F" );

        s
            .Key( TestKeys.F )
            .Key( TestKeys.F, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );

        s.Key( TestKeys.F );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode, Tool.Text )]
    [InlineData( CommandNames.EnterCalloutMode, Tool.Callout )]
    [InlineData( CommandNames.EnterSelectMode, Tool.Select )]
    [InlineData( CommandNames.EnterHighlighterMode, Tool.Highlighter )]
    [InlineData( CommandNames.EnterObjectEraserMode, Tool.Eraser )]
    public void ChoosingTheActiveToolFromAMenuOrThePaletteKeepsIt( string command, Tool tool )
    {
        var s = Scenario
            .Start( )
            .Command( command )
            .Command( command );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ClickingTheActiveToolOnTheToolbarKeepsIt( )
    {
        var s = Scenario.Start( );
        for ( var click = 0; click < 2; click++ )
        {
            var button = s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:tool.select" ).Bounds.Center;

            s
                .Press( button.X, button.Y )
                .Release( );
        }

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void InkSamplingAndReleaseSmoothingKeepEndpointsAndHighlighterStyle( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 200.4f, 200 )
            .Move( 220, 210 )
            .Move( 230, 200 )
            .Move( 240, 210 )
            .Release( );

        var ink = ( StrokeShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( new Point2( 0, 0 ), ink.Points[0] );
        Assert.Equal( new Point2( 40, 10 ), ink.Points[^1] );
        Assert.DoesNotContain( new Point2( 0.4f, 0 ), ink.Points );
        s
            .Command( CommandNames.EnterHighlighterMode )
            .Press( 300, 300 )
            .Move( 340, 340 )
            .Release( );

        var highlight = ( StrokeShape ) s.Scene.Shapes[^1];
        Assert.Equal( new Rgba( 255, 230, 70 ), highlight.Style.Stroke );
        Assert.Equal( 0.35f, highlight.Style.Opacity );
        Assert.Equal( MathF.Max( 16, 2.5f *
                                     s.Session.Tools.StyleFor( Tool.Pen )
                                         .Width ), highlight.Style.Width );
    }

    [Fact]
    public void TopmostShiftMarqueeGroupAndFourPixelThresholdPreserveIdentity( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 300 )
            .Release( )
            .Press( 220, 220 )
            .Move( 320, 320 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        var last = s.Scene.Shapes[^1].Id;
        s
            .Press( 250, 250 )
            .Move( 252, 252 )
            .Release( );

        Assert.Equal( last, s.App.State.Primary );
        Assert.Equal( 2, s.UndoCount );
        s
            .Press( 210, 210, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( 2, s.App.State.Selection.Length );
        s.Command( CommandNames.GroupSelection );
        s
            .Press( 500, 500 )
            .Release( )
            .Press( 250, 250 )
            .Release( );

        Assert.Equal( 2, s.App.State.Selection.Length );
        s
            .Press( 100, 100 )
            .Move( 310, 310 )
            .Release( );

        Assert.Equal( 2, s.App.State.Selection.Length );
        var before = s
            .Scene.Shapes.Select( shape => shape.Id )
            .ToArray( );

        s
            .Key( TestKeys.Tab )
            .Key( TestKeys.ShiftTab );

        Assert.Equal( before, s.Scene.Shapes.Select( shape => shape.Id ) );
    }

    [Fact]
    public void EndpointResizeKeepsOppositeEndpointAndShiftKeepsSlope( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterLineMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Equal( 2, s
            .App.Build( )
            .Count( node => node.Payload is WidgetVisual { Kind: WidgetKind.Handle } ) );

        s
            .Press( 300, 250, Modifiers.Shift )
            .Move( 400, 250, Modifiers.Shift )
            .Release( Modifiers.Shift );

        var line = ( LineShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( new Point2( 200, 200 ), line.Placement.Origin );
        Assert.Equal( new Point2( 180, 90 ), line.End );
        Assert.Equal( 2, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( new Point2( 100, 50 ), (( LineShape ) s.Scene.Shapes[0]).End );
    }

    [Fact]
    public void RectangleResizeShiftKeepsAspectAndCalloutRadiusKeepsItsNumber( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s
            .Press( 300, 250, Modifiers.Shift )
            .Move( 400, 280, Modifiers.Shift )
            .Release( Modifiers.Shift );

        var box = ( RectangleShape ) s.Scene.Shapes[0];
        Assert.Equal( new Size2( 200, 100 ), box.Size );
        s
            .Command( CommandNames.EnterCalloutMode )
            .Press( 500, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        s
            .Press( 500, 400 )
            .Release( )
            .Press( 518, 400 )
            .Move( 540, 400 )
            .Release( );

        var callout = ( CalloutShape ) s.Scene.Shapes[^1];
        Assert.Equal( 1, callout.Number );
        Assert.Equal( 40, callout.Radius );
        Assert.Equal( new Point2( 500, 400 ), callout.Placement.Origin );
        s
            .Command( CommandNames.EnterCalloutMode )
            .Press( 600, 400 )
            .Release( );

        Assert.Equal( 2, (( CalloutShape ) s.Scene.Shapes[^1]).Number );
    }

    [Fact]
    public void WheelAndKeyboardStepsRespectRangesAndNamedModernColors( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 400 )
            .Scroll( 1 )
            .Scroll( 1, source: ScrollSource.Finger );

        Assert.Equal( 7.6f, s.Session.Tools.StyleFor( Tool.Pen )
            .Width, 3 );

        var font = s.Session.Tools.Text.Size;
        s.Scroll( 1, Modifiers.Shift );
        Assert.Equal( font + 2.45f, s.Session.Tools.Text.Size, 3 );
        s.Command( CommandNames.SetColorPurple );
        Assert.Equal( new Rgba( 175, 82, 222 ), s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        s.Scroll( 1000 );
        Assert.Equal( s.Session.Tools.MaxThickness, s.Session.Tools.StyleFor( Tool.Pen )
            .Width );
    }

    [Theory]
    [InlineData( TestKeys.R, "r", "style.set-color-red", 255, 64, 64 )]
    [InlineData( "G", "g", "style.set-color-green", 67, 217, 81 )]
    [InlineData( TestKeys.B, "b", "style.set-color-blue", 64, 156, 255 )]
    [InlineData( "Y", "y", "style.set-color-yellow", 255, 214, 10 )]
    [InlineData( "O", "o", "style.set-color-orange", 255, 149, 0 )]
    [InlineData( "P", "p", "style.set-color-pink", 255, 64, 255 )]
    [InlineData( "W", "w", "style.set-color-white", 255, 255, 255 )]
    [InlineData( "K", "k", "style.set-color-black", 0, 0, 0 )]
    public void EachNamedColorKeyAndCommandIdDrawsItsExactColor( string key, string text, string commandId, byte red, byte green, byte blue )
    {
        var expected = new Rgba( red, green, blue );

        var byKey = Scenario
            .Start( )
            .Command( CommandNames.SetDrawingColor, "#123456" )
            .Key( key, text: text )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        Assert.Equal( expected, Assert.IsType<StrokeShape>( Assert.Single( byKey.Scene.Shapes ) )
            .Style.Stroke );

        var byId = Scenario
            .Start( )
            .Command( CommandNames.SetDrawingColor, "#123456" )
            .Command( commandId )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        Assert.Equal( expected, Assert.IsType<StrokeShape>( Assert.Single( byId.Scene.Shapes ) )
            .Style.Stroke );
    }

    [Theory]
    [InlineData( 0, 10, 3 )]
    [InlineData( 1, 5, 3 )]
    [InlineData( 6, 0, 2 )]
    public void SmoothingIsReleaseOnlyAndRetainsEndpoints( int passes, int middle, int count )
    {
        var config = new SharpMarker.Config.AppConfig { Drawing = new( ) { SmoothingPasses = passes } };
        var s = Scenario
            .Start( config )
            .Press( 200, 200 )
            .Move( 210, 210 )
            .Move( 220, 200 );

        s.App.Build( );
        Assert.Equal( new Point2( 10, 10 ), (( StrokeShape ) s.App.State.Preview!.Shapes[0]).Points[1] );
        s.Release( );
        var stroke = ( StrokeShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( count, stroke.Points.Length );
        Assert.Equal( new Point2( 0, 0 ), stroke.Points[0] );
        Assert.Equal( new Point2( 20, 0 ), stroke.Points[^1] );
        if ( count == 3 )
        {
            Assert.Equal( middle, stroke.Points[1].Y );
        }
    }
}
