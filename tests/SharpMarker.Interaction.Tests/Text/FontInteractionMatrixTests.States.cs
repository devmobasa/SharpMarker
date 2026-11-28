using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    private static IReadOnlyDictionary<string, ActiveCase> Cases( )
    {
        var cases = new Dictionary<string, ActiveCase>
        {
            ["idle"] = new( _ => { } ),
            ["move"] = new( s => s
                .Press( 200, 405 )
                .Move( 260, 450 ), Refuse: true, Captured: true ),
            ["resize"] = new( s => DragHandle( s, "selection:se" ), Refuse: true, Captured: true ),
            ["rotation"] = new( s => DragHandle( s, "selection:rotate" ), Refuse: true, Captured: true ),
            ["bend"] = new( s => DragHandle( s, "selection:bend" ), Refuse: true, Captured: true ),
            ["endpoint"] = new( s => DragHandle( s, "selection:end" ), Refuse: true, Captured: true ),
            ["vertex"] = new( s => DragHandle( s, "selection:vertex:0" ), Refuse: true, Captured: true ),
            ["radius"] = new( s => DragHandle( s, "selection:radius" ), Refuse: true, Captured: true ),
            ["marquee"] = new( s => s
                .Press( 800, 650 )
                .Move( 1000, 750 ), Refuse: true, Captured: true ),
            ["polygon-draft"] = new( s => s
                .Command( CommandNames.EnterFreeformPolygonMode )
                .Press( 700, 500 )
                .Release( )
                .Advance( 500 )
                .Press( 850, 500 )
                .Release( ), Refuse: true ),
            ["property-preview"] = new( _ => { }, Refuse: true, Edit: s => Preview( s, "fontSize", 40 ) ),
            ["default-preview"] = new( s => s.Command( CommandNames.EnterPenMode ), Refuse: true, Edit: s => Preview( s, "width", 10 ) ),
            ["crop"] = new( s => s.Command( CommandNames.CropImage ), Refuse: true, Surface: "image-crop" ),
            ["crop-drag"] = new( s =>
            {
                s.Command( CommandNames.CropImage );
                DragHandle( s, "image-crop:nw" );
            }, Refuse: true, Surface: "image-crop", Captured: true ),
            ["callout"] = new( s => s
                .Command( CommandNames.EnterCalloutMode )
                .Press( 700, 500 ), Refuse: true, Captured: true ),
            ["laser"] = new( s => s
                .Command( CommandNames.ToggleLaserPointer )
                .Move( 700, 500 ) ),
            ["laser-press"] = new( s => s
                .Command( CommandNames.ToggleLaserPointer )
                .Press( 700, 500 ), Refuse: true, Captured: true ),
            ["spotlight-press"] = new( s => s
                .Command( CommandNames.ToggleSpotlight )
                .Press( 700, 500 ), Refuse: true, Captured: true ),
            ["zoom-pan"] = new( s => s
                .Command( CommandNames.ZoomIn )
                .Press( 700, 500, button: MouseButton.Middle )
                .Move( 750, 550 ), Refuse: true, Captured: true ),
            ["board-pan"] = new( s => s
                .Command( CommandNames.ToggleWhiteboard )
                .Key( TestKeys.Space )
                .Press( 700, 500 )
                .Move( 750, 550 ), Refuse: true, Captured: true ),
            ["recognition-settling"] = new( s => Stroke( s, "toggle_shape_pen" )
                .Release( )
                .Advance( 100 ) ),
            ["text-new"] = new( s => Draft( s ), Text: true, Surface: TestSurfaceNames.Text ),
            ["text-existing"] = new( s => s
                .Command( CommandNames.EditSelectionText )
                .Key( TestKeys.End )
                .Text( " edited" ), Text: true, Surface: TestSurfaceNames.Text ),
            ["text-composition"] = new( s => Draft( s )
                .Send( new TextPreedit( 0, "pending", 0, 7 ) ), Text: true, Surface: TestSurfaceNames.Text ),
            ["text-selection"] = new( s => DragText( Draft( s ) ), Refuse: true, Text: true, Surface: TestSurfaceNames.Text, Captured: true ),
            ["sticky-text"] = new( s => s
                .Command( CommandNames.EnterStickyNoteMode )
                .Press( 700, 500 )
                .Release( )
                .Text( "sticky draft" ), Text: true, Surface: TestSurfaceNames.Text )
        };

        foreach ( var command in new[]
                 {
                     "enter_pen_mode", "enter_highlighter_mode", "toggle_shape_pen", "enter_rectangle_mode", "enter_ellipse_mode", "enter_line_mode",
                     "enter_arrow_mode", "enter_triangle_mode", "enter_parallelogram_mode", "enter_rhombus_mode", "enter_polygon_mode",
                     "enter_object_eraser_mode", "enter_redaction_mode"
                 } )
        {
            cases.Add( command, new( s => Stroke( s, command ), Refuse: true, Captured: true ) );
        }

        cases.Add( "pixel-eraser", new( s => Stroke( s.Command( CommandNames.EraserModePixel ), "enter_object_eraser_mode" ), Refuse: true, Captured: true ) );
        AddPanels( cases );
        AddOperations( cases );
        AddPendingInteractions( cases );

        return cases;
    }

    private static Scenario Prepare( string state, Route route, bool undo = false, Action<Scenario>? beforeState = null,
        Action<StyleEditSession>? previewed = null, bool whiteboard = false )
    {
        var session = Seed( state );
        if ( whiteboard )
        {
            session = BoardEdits.MovePage( session, session.Document.ActiveScene, BoardId.Whiteboard ).Value;
        }

        var defaults = new AppConfig( );
        // Neither the previous family nor the next style preset has a default key; the matrix gives each one.
        var keybindings = defaults
            .Keybindings.Add( new( "style.cycle-font-family-previous" ), ["Ctrl+Alt+J"] )
            .Add( new( "style.choose-style-preset" ), ["Ctrl+Alt+Y"] );

        var s = Scenario.Start( defaults with { Keybindings = keybindings }, session, new( 1280, 900 ) );

        s.App.ConfigureFonts( new( [] ) );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.SetFontFamily, "Serif" )
            .Command( CommandNames.Undo );

        if ( undo )
        {
            s.Command( CommandNames.Redo );
        }

        s.App.ConfigureStyles( [Preset( s )], s.App.State.StyleLibrary.Palettes );
        if ( route == Route.RestorePreset )
        {
            s.Command( CommandNames.ChooseStylePreset, PresetId );
        }

        if ( session.Document.Active.Shapes.Length > 1 && !state.StartsWith( "group-", StringComparison.Ordinal ) )
        {
            s
                .Key( TestKeys.Escape )
                .Command( CommandNames.SelectNextObject )
                .Command( CommandNames.SelectNextObject );

            Assert.Equal( session.Document.Active.Shapes[^1].Id, Assert.Single( s.App.State.Selection ) );
        }

        beforeState?.Invoke( s );
        Interactions[state]
            .Begin( s );

        if ( Interactions[state]
                .Edit?.Invoke( s ) is { } edit )
        {
            previewed?.Invoke( edit );
        }

        return s;
    }

    private static Session Seed( string state )
    {
        var session = state.StartsWith( "crop", StringComparison.Ordinal ) ? ImageEditingTests.ImageSession( ) : Session.Create( );
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 150, 400 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Text ),
            Text = "Font matrix text",
            TextStyle = session.Tools.Text
        };

        Shape? extra = state switch
        {
            "bend" or "endpoint" => new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 700, 300 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Arrow ),
                End = new( 200, 0 ),
                ArrowStyle = ArrowStyle.Curved,
                Bend = .25f
            },
            "vertex" => new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 700, 300 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Polygon ),
                Generator = new( PolygonGeneratorKind.Freeform ),
                Vertices = [new( 0, 0 ), new( 150, 0 ), new( 120, 100 )]
            },
            "radius" => new CalloutShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 700, 300 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Callout ),
                Number = 1,
                Radius = 30
            },
            "group-move" or "group-resize" or "group-rotation" => text with { Id = ShapeId.New( ), Placement = new( new( 700, 300 ), 0 ) },
            _ => session.Document.Active.Shapes.FirstOrDefault( )
        };

        return session with
        {
            Document = session.Document with { Scenes = [session.Document.Active with { Shapes = extra is null ? [text] : [text, extra] }] }
        };
    }

    private static void DragHandle( Scenario s, string owner )
    {
        var handle = Assert.Single( s.App.Build( ), node => node.Key.Owner == owner ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 35, handle.Y + 25 );
    }

    private static Scenario Stroke( Scenario s, string command ) => s
        .Command( command )
        .Press( 700, 500 )
        .Move( 750, 500 )
        .Move( 850, 500 );

    private static Scenario Draft( Scenario s ) => s
        .Command( CommandNames.EnterTextMode )
        .Press( 700, 500 )
        .Release( )
        .Text( "draft text" );

    private static void DragText( Scenario s )
    {
        var bounds = s.App.State.Kinds.WorldBounds( s.App.Widgets.TypedShape!, s.App.State.ShapeContext );
        s
            .Press( bounds.Center.X, bounds.Center.Y )
            .Move( bounds.Center.X + 20, bounds.Center.Y );
    }

    private static StyleEditSession Preview( Scenario s, string property, float value )
    {
        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );
        Assert.True( edit.Preview( property, new PropertyValue.Number( value ) ) );

        return edit;
    }
}
