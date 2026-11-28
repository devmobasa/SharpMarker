using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DragToolsTests
{
    [Theory]
    [InlineData( Modifiers.None, false, "arrow" )]
    [InlineData( Modifiers.Shift, false, "rectangle" )]
    [InlineData( Modifiers.Ctrl, false, "ellipse" )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift, false, "line" )]
    [InlineData( Modifiers.None, true, "stroke" )]
    [InlineData( Modifiers.Shift, true, "rectangle" )]
    [InlineData( Modifiers.Ctrl, true, "ellipse" )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift, true, "line" )]
    public void CustomSlotsAndModifierPriorityDrawOneUndoableShape( Modifiers mods, bool tab, string expected )
    {
        var s = Scenario.Start( CustomConfig( ) );
        if ( tab )
        {
            s.Key( TestKeys.Tab );
        }

        Drag( s, MouseButton.Left, mods );
        var shape = Assert.Single( s.Scene.Shapes );
        Assert.Equal( expected, s.App.State.Kinds.For( shape ).TypeName );
        if ( tab && mods == Modifiers.None )
        {
            Assert.Equal( StrokeKind.Highlighter, Assert.IsType<StrokeShape>( shape ).Kind );
        }

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( MouseButton.Right, Modifiers.None, false )]
    [InlineData( MouseButton.Right, Modifiers.Shift, false )]
    [InlineData( MouseButton.Right, Modifiers.Ctrl, false )]
    [InlineData( MouseButton.Right, Modifiers.Ctrl | Modifiers.Shift, false )]
    [InlineData( MouseButton.Right, Modifiers.None, true )]
    [InlineData( MouseButton.Middle, Modifiers.None, false )]
    [InlineData( MouseButton.Middle, Modifiers.Shift, false )]
    [InlineData( MouseButton.Middle, Modifiers.Ctrl, false )]
    [InlineData( MouseButton.Middle, Modifiers.Ctrl | Modifiers.Shift, false )]
    [InlineData( MouseButton.Middle, Modifiers.None, true )]
    public void ButtonMappingsKeepTheCurrentToolAndStylesAndOwnTheirRelease( MouseButton button, Modifiers mods, bool tab )
    {
        var s = Scenario.Start( ButtonConfig( mods, tab ) ).Command( CommandNames.EnterSelectMode );
        var tools = s.Session.Tools;
        if ( tab )
        {
            s.Key( TestKeys.Tab );
        }

        s.Press( 300, 300, mods, button ).Move( 400, 350, mods );
        Assert.Equal( "canvas", s.App.Router.Captured?.Value );
        s.Press( 400, 350 ).Release( );
        Assert.Empty( s.Scene.Shapes );
        Assert.True( s.App.HasGesture );
        s.Release( mods, button );

        var line = Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( new Point2( 300, 300 ), line.Placement.Origin );
        Assert.Equal( new Point2( 100, 50 ), line.End );
        Assert.Equal( new Rgba( 18, 52, 86, 120 ), line.Style.Stroke );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( 1, s.UndoCount );
        Assert.DoesNotContain( "radial", s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
    }

    [Fact]
    public void LeftButtonDefaultsInheritFlatToolsAndCanOverrideOnlyTheirColour( )
    {
        var config = CustomConfig( );
        config = config with
        {
            Drawing = config.Drawing with { DragTools = new( ) { Left = new( ) { ShiftDragColor = "blue", CtrlDragTool = DragTool.Line } } }
        };
        var s = Scenario.Start( config );
        var tools = s.Session.Tools;
        Drag( s, MouseButton.Left, Modifiers.Shift );
        Assert.Equal( DrawingColors.Named( "blue" ), Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) ).Style.Stroke );
        Drag( s, MouseButton.Left, Modifiers.Ctrl );
        Assert.IsType<LineShape>( s.Scene.Shapes[^1] );
        Assert.Equal( tools, s.Session.Tools );
    }

    [Fact]
    public void SelectKeepsItsShiftBoxAndPolygonItsShiftConstraint( )
    {
        var s = Scenario.Start( CustomConfig( ) );
        Drag( s, MouseButton.Left );
        s.Command( CommandNames.EnterSelectMode ).Press( 350, 325 ).Release( );
        Assert.Single( s.App.State.Selection );
        s.Press( 500, 350, Modifiers.Shift ).Move( 600, 400, Modifiers.Shift ).Release( Modifiers.Shift );
        Assert.Single( s.Scene.Shapes );
        Assert.Single( s.App.State.Selection );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );

        s.Command( CommandNames.EnterPolygonMode );
        Drag( s, MouseButton.Left, Modifiers.Shift );
        Assert.IsType<PolygonShape>( s.Scene.Shapes[^1] );
    }

    [Fact]
    public void ReloadCancelsAnOldButtonDragAndTheNextPressUsesTheNewMappingAndHelp( )
    {
        var s = Scenario.Start( ButtonConfig( ) );
        s.Press( 300, 300, button: MouseButton.Right ).Move( 400, 350 );
        var config = s.App.State.Config;
        var drawing = config.Drawing with
        {
            ShiftDragTool = DragTool.Polygon,
            DragTools = config.Drawing.DragTools with { Right = new( ) { DragTool = DragTool.Ellipse, DragColor = "green" } }
        };

        s.App.ApplyConfiguration( config with { Drawing = drawing } );
        s.Release( button: MouseButton.Right );
        Assert.Empty( s.Scene.Shapes );
        Assert.False( s.App.HasGesture );
        Drag( s, MouseButton.Right );
        Assert.Equal( DrawingColors.Named( "green" ), Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) ).Style.Stroke );
        Assert.Contains( "Left: Polygon", s.App.Commands.Get( CommandNames.DrawLine ).Label, StringComparison.Ordinal );
        Assert.Contains( "Right: Ellipse (green)", s.App.Commands.Get( CommandNames.DrawFreehand ).Label, StringComparison.Ordinal );
        s.Command( CommandNames.ToggleHelp ).Text( "Right:" );
        Assert.Contains( "Right: Ellipse (green)", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Fact]
    public void MappedButtonsOnlyDrawWhilePassthroughOwnsInputAndUseOneStroke( )
    {
        var s = Scenario.Start( ButtonConfig( ) );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Drag( s, MouseButton.Right );
        Assert.Empty( s.Scene.Shapes );
        Assert.True( s.App.PassingThrough );
        s.Command( CommandNames.PassthroughDrawStroke );
        Drag( s, MouseButton.Middle );
        Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.True( s.App.PassingThrough );
        Assert.True( s.App.Passthrough );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void UnmappedButtonSlotsKeepMenusAndZoomPanEvenWhenOtherSlotsAreConfigured( )
    {
        var s = Scenario.Start( ButtonConfig( Modifiers.Shift ) );
        s.Press( 300, 300, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        s.Key( TestKeys.Escape );
        s.Press( 300, 300, button: MouseButton.Middle ).Release( button: MouseButton.Middle );
        Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
        s.Key( TestKeys.Escape ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.ZoomIn );
        var before = s.App.State.Viewport.Pan;
        Drag( s, MouseButton.Middle );
        Assert.NotEqual( before, s.App.State.Viewport.Pan );
        Assert.Empty( s.Scene.Shapes );

        before = s.App.State.Viewport.Pan;
        Drag( s, MouseButton.Middle, Modifiers.Shift );
        Assert.Equal( before, s.App.State.Viewport.Pan );
        Assert.IsType<LineShape>( Assert.Single( s.Scene.Shapes ) );
    }

    [Theory]
    [InlineData( MouseButton.Right )]
    [InlineData( MouseButton.Middle )]
    public void CancelingAColouredButtonDragKeepsTheToolAndItsStyles( MouseButton button )
    {
        var s = Scenario.Start( ButtonConfig( ) ).Command( CommandNames.EnterHighlighterMode );
        var tools = s.Session.Tools;
        s.Press( 300, 300, button: button ).Move( 400, 350 ).Key( TestKeys.Escape ).Release( button: button );

        Assert.False( s.App.HasGesture );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void GeneratedPolygonMappingNeverStartsAFreeformDraftAndRedactionKeepsItsCaptureGuard( )
    {
        var config = new AppConfig { Drawing = new( ) { DragTool = DragTool.Polygon, CtrlDragTool = DragTool.Redaction } };
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { Polygon = new( PolygonGeneratorKind.Freeform ) } };
        var s = Scenario.Start( config, session );
        Drag( s, MouseButton.Left );
        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( PolygonGeneratorKind.Regular, polygon.Generator.Kind );
        Assert.Equal( 3, polygon.Vertices.Length );
        Assert.False( s.App.HasGesture );
        s.Command( CommandNames.RedactionBlur );
        config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Capture = config.Capture with { Enabled = false } } );
        Drag( s, MouseButton.Left, Modifiers.Ctrl );
        Assert.Single( s.Scene.Shapes );
        Assert.Contains( "Desktop capture is disabled", s.App.State.Notices.Text, StringComparison.Ordinal );
    }

    private static void Drag( Scenario s, MouseButton button, Modifiers mods = Modifiers.None ) =>
        s.Press( 300, 300, mods, button ).Move( 400, 350, mods ).Release( mods, button );

    private static AppConfig CustomConfig( ) => new( )
    {
        Drawing = new( )
        {
            DragTool = DragTool.Arrow,
            ShiftDragTool = DragTool.Rectangle,
            CtrlDragTool = DragTool.Ellipse,
            CtrlShiftDragTool = DragTool.Line,
            TabDragTool = DragTool.Highlighter
        }
    };

    private static AppConfig ButtonConfig( Modifiers mods = Modifiers.None, bool tab = false )
    {
        var button = (mods, tab) switch
        {
            (Modifiers.Shift, _ ) => new DragButtonConfig { ShiftDragTool = DragTool.Line, ShiftDragColor = "#12345678" },
            (Modifiers.Ctrl, _ ) => new DragButtonConfig { CtrlDragTool = DragTool.Line, CtrlDragColor = "#12345678" },
            (Modifiers.Ctrl | Modifiers.Shift, _ ) => new DragButtonConfig { CtrlShiftDragTool = DragTool.Line, CtrlShiftDragColor = "#12345678" },
            (_, true ) => new DragButtonConfig { TabDragTool = DragTool.Line, TabDragColor = "#12345678" },
            _ => new DragButtonConfig { DragTool = DragTool.Line, DragColor = "#12345678" }
        };

        return new( ) { Drawing = new( ) { DragTools = new( ) { Right = button, Middle = button } } };
    }
}
