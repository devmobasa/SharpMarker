using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotIndicatorTests
{
    [Theory]
    [InlineData( Tool.Rectangle, false )]
    [InlineData( Tool.Arrow, false )]
    [InlineData( Tool.Polygon, false )]
    [InlineData( Tool.Redaction, false )]
    [InlineData( Tool.Pen, false )]
    [InlineData( Tool.Highlighter, false )]
    [InlineData( Tool.ShapePen, false )]
    [InlineData( Tool.Eraser, false )]
    [InlineData( Tool.Text, false )]
    [InlineData( Tool.Text, true )]
    public void ApplyingEachKindLightsItsSlot( Tool tool, bool note )
    {
        var s = Start( );

        LoadSlot( s, Slot( tool, note ) );

        Assert.False( Lit( s ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.True( Lit( s ) );
    }

    [Theory]
    [InlineData( CommandNames.SetDrawingColor )]
    [InlineData( CommandNames.SetDrawingThickness )]
    [InlineData( CommandNames.SetDrawingOpacity )]
    [InlineData( CommandNames.SetDrawingFill )]
    [InlineData( CommandNames.EnterPenMode )]
    public void ManualChangesDarkenAndRestoringTheValueRelights( string command )
    {
        var s = Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.True( Lit( s ) );
        var original = s.Session.Tools.StyleFor( Tool.Rectangle );

        ChangeStyle( s, command );

        Assert.False( Lit( s ) );

        RestoreStyle( s, command, original );

        Assert.True( Lit( s ) );
    }

    [Fact]
    public void SaveDuplicatesAndClearUpdateImmediatelyAndEmptySlotsStayDark( )
    {
        var s = Start( );
        Assert.All( Slots( s ), slot => Assert.False( slot.Checked ) );

        s
            .Key( "Shift+1" )
            .Key( "Shift+2" );

        Assert.True( Lit( s ) );
        Assert.True( Lit( s, "toolbar:slot:2" ) );
        Assert.False( Lit( s, "toolbar:slot:3" ) );

        s.Key( "Ctrl+1" );

        Assert.False( Lit( s ) );
        Assert.True( Lit( s, "toolbar:slot:2" ) );
    }

    [Theory]
    [InlineData( Tool.Pen, "enter_pen_mode", null )]
    [InlineData( Tool.Highlighter, "enter_highlighter_mode", null )]
    [InlineData( Tool.ShapePen, "toggle_shape_pen", null )]
    [InlineData( Tool.Arrow, "enter_arrow_mode", "arrow_heads_start" )]
    [InlineData( Tool.Polygon, "enter_polygon_mode", "enter_triangle_mode" )]
    [InlineData( Tool.Redaction, "enter_redaction_mode", "redaction_pixelate" )]
    [InlineData( Tool.Eraser, "eraser_mode_pixel", "eraser_mode_object" )]
    [InlineData( Tool.Text, "enter_text_mode", "enter_sticky_note_mode" )]
    [InlineData( Tool.Text, "enter_sticky_note_mode", "note_color_pink" )]
    public void AppliedOptionsRefreshTheHighlight( Tool tool, string choose, string? change )
    {
        var s = Start( )
            .Command( choose )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.True( Lit( s ) );

        if ( tool is Tool.Pen or Tool.Highlighter or Tool.ShapePen )
        {
            var config = s.App.State.Config;
            s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { SmoothingPasses = LocalIndicator.SmoothingPasses } } );
        }
        else if ( change is not null )
        {
            s.Command( change );
        }

        Assert.False( Lit( s ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.True( Lit( s ) );
    }

    [Fact]
    public void RecognitionSensitivityAloneInvalidatesTheHighlight( )
    {
        var s = Start( )
            .Command( CommandNames.ToggleShapePen )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.True( Lit( s ) );
        var session = s.Session;
        var config = s.App.State.Config;

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:pen-feel" ).Bounds.Center;
        s
            .Press( chip.X, chip.Y )
            .Release( );

        var feel = Assert.IsType<PenFeelVisual>( s
            .App.Build( )
            .Single( node => node.Payload is PenFeelVisual )
            .Payload );
        var bar = PenFeelLayout.Bar( feel.Panel, LocalIndicator.DetectionSection, 0, LocalIndicator.DetectionBars ).Center;
        s
            .Press( bar.X, bar.Y )
            .Release( );

        Assert.Same( session, s.Session );
        Assert.False( Lit( s ) );

        s.App.ApplyConfiguration( config );

        Assert.True( Lit( s ) );
    }

    [Fact]
    public void RectangleIgnoresUnappliedOptions( )
    {
        var s = Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( PresetSlotCommands.Save( 1 ) );

        Assert.True( Lit( s ) );

        s
            .Command( CommandNames.SetDrawingFontSize, LocalIndicator.FontSize )
            .Command( CommandNames.ArrowHeadsBoth )
            .Command( CommandNames.RedactionPixelate )
            .Command( CommandNames.EnterTriangleMode )
            .Command( CommandNames.EraserModePixel )
            .Command( CommandNames.EnterStickyNoteMode )
            .Command( CommandNames.NoteColorPink );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with
        {
            Drawing = config.Drawing with { SmoothingPasses = LocalIndicator.SmoothingPasses, RecognitionSensitivity = LocalIndicator.Sensitivity }
        } );

        s.Command( CommandNames.EnterRectangleMode );

        Assert.True( Lit( s ) );
    }

    [Fact]
    public void SelectionDoesNotReplaceNextDrawingSettingsForTheHighlight( )
    {
        var s = Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorBlue )
            .Press( LocalIndicator.ShapeLeft, LocalIndicator.ShapeTop )
            .Move( LocalIndicator.ShapeRight, LocalIndicator.ShapeBottom )
            .Release( )
            .Command( CommandNames.SetColorRed )
            .Command( CommandNames.EnterSelectMode )
            .Command( PresetSlotCommands.Save( 1 ) )
            .Command( CommandNames.SelectAllObjects );

        Assert.False( s.App.State.Selection.IsEmpty );
        Assert.NotEqual( s.App.State.StyleLibrary.PresetSlots[0]!.Style, s.Scene.Shapes[0].Style );
        Assert.True( Lit( s ) );

        s.Command( CommandNames.SetDrawingColor, LocalIndicator.Blue );

        Assert.False( Lit( s ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( s.App.State.StyleLibrary.PresetSlots[0]!.Style, s.Scene.Shapes[0].Style );
        Assert.False( Lit( s ) );
    }

    [Theory]
    [MemberData( nameof( SessionSettings ) )]
    public void OnlyTheSessionFieldsWrittenByTheSlotAffectItsHighlight( PresetSlot slot, ToolSettings tools, bool expected )
    {
        var s = Scenario.Start( session: Session.Create( ) with { Tools = tools },
            size: new( LocalIndicator.OutputWidth, LocalIndicator.OutputHeight ) );

        LoadSlot( s, slot );

        Assert.Equal( expected, Lit( s ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.True( Lit( s ) );
    }

    public static TheoryData<PresetSlot, ToolSettings, bool> SessionSettings( )
    {
        var cases = new TheoryData<PresetSlot, ToolSettings, bool>( );
        AddToolSettings( cases, Tool.Rectangle, text: false, smoothing: false );
        AddToolSettings( cases, Tool.Arrow, text: true, smoothing: false );
        AddToolSettings( cases, Tool.Polygon, text: false, smoothing: false );
        AddToolSettings( cases, Tool.Redaction, text: false, smoothing: false );
        AddToolSettings( cases, Tool.Pen, text: false, smoothing: true );
        AddToolSettings( cases, Tool.Highlighter, text: false, smoothing: true );
        AddToolSettings( cases, Tool.ShapePen, text: false, smoothing: true );
        AddToolSettings( cases, Tool.Eraser, text: false, smoothing: false );
        AddToolSettings( cases, Tool.Text, text: true, smoothing: false );

        return cases;
    }

    private static void AddToolSettings( TheoryData<PresetSlot, ToolSettings, bool> cases, Tool tool, bool text, bool smoothing )
    {
        var slot = Slot( tool, false ) with { RecognitionSensitivity = null, PixelEraser = false };
        var tools = MatchingTools( slot );
        var target = tool == Tool.ShapePen ? Tool.Pen : tool;
        cases.Add( slot, tools, true );
        cases.Add( slot, tools.WithStyle( target, slot.Style with { Cap = LineCap.Butt } ), false );
        cases.Add( slot, tools.WithStyle( target, slot.Style with { Join = LineJoin.Miter } ), false );
        cases.Add( slot, tools.WithStyle( Tool.ShapePen, slot.Style with { Stroke = DrawingColors.Named( "red" ) } ), true );
        cases.Add( slot, tools with { Text = tools.Text with { Size = tools.Text.Size + 1 } }, !text );
        cases.Add( slot, tools with { Text = tools.Text with { Background = LocalIndicator.Blue } }, !text );
        cases.Add( slot, tools with { SmoothingPasses = tools.SmoothingPasses + 1 }, !smoothing );
        cases.Add( slot, tools with { LastFill = DrawingColors.Named( "red" ) }, true );
        cases.Add( slot, tools with { Arrow = tools.Arrow with { Numbered = !tools.Arrow.Numbered } }, slot.Arrow is null );
        cases.Add( slot, tools with { Polygon = tools.Polygon with { Skew = LocalIndicator.PolygonSkew } }, slot.Polygon is null );
        cases.Add( slot, tools with { Redaction = tools.Redaction with { Strength = tools.Redaction.Strength + 1 } }, slot.Redaction is null );

        if ( tool is not (Tool.Pen or Tool.ShapePen) )
        {
            cases.Add( slot, tools.WithStyle( Tool.Pen, slot.Style with { Stroke = DrawingColors.Named( "red" ) } ), true );
        }

        var arrow = new ArrowDefaults( Numbered: true );
        var polygon = new PolygonGenerator( PolygonGeneratorKind.Regular );
        var redaction = new RedactionDefaults( );
        var optional = slot with { Arrow = arrow, Polygon = polygon, Redaction = redaction };
        var optionalTools = MatchingTools( optional );
        cases.Add( optional, optionalTools, true );
        cases.Add( optional, optionalTools with { Arrow = arrow with { Numbered = false } }, false );
        cases.Add( optional, optionalTools with { Polygon = polygon with { Skew = LocalIndicator.PolygonSkew } }, false );
        var changedRedaction = optionalTools with { Redaction = redaction with { Strength = redaction.Strength + 1 } };
        cases.Add( optional, changedRedaction, false );
    }

    private static ToolSettings MatchingTools( PresetSlot slot )
    {
        var tools = ToolSettings.Create( ) with
        {
            CurrentTool = slot.Tool,
            Text = slot.Text,
            SmoothingPasses = slot.SmoothingPasses,
            Arrow = slot.Arrow ?? new( ),
            Polygon = slot.Polygon ?? new( PolygonGeneratorKind.Regular ),
            Redaction = slot.Redaction ?? new( )
        };

        return tools.WithStyle( slot.Tool == Tool.ShapePen ? Tool.Pen : slot.Tool, slot.Style );
    }

    private static Scenario Start( ) => Scenario.Start( size: new( LocalIndicator.OutputWidth, LocalIndicator.OutputHeight ) );

    private static PresetSlot Slot( Tool tool, bool note ) => new( tool, LocalIndicator.Style, new( "Monospace", LocalIndicator.FontSize ) )
    {
        SmoothingPasses = LocalIndicator.SmoothingPasses,
        RecognitionSensitivity = tool == Tool.ShapePen ? LocalIndicator.Sensitivity : null,
        Arrow = tool == Tool.Arrow ? new( ArrowStyle.Curved, ArrowHeads.Both, true ) : null,
        Polygon = tool == Tool.Polygon ? new( PolygonGeneratorKind.Regular, LocalIndicator.PolygonSides ) : null,
        Redaction = tool == Tool.Redaction ? new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, LocalIndicator.RedactionStrength ) : null,
        PixelEraser = tool == Tool.Eraser,
        StickyNote = note,
        NoteColor = note ? LocalIndicator.Blue : null
    };

    private static void LoadSlot( Scenario s, PresetSlot slot ) =>
        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets, s.App.State.StyleLibrary.Palettes, PresetSlots.Empty.SetItem( 0, slot ) );

    private static IEnumerable<WidgetVisual> Slots( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Where( widget => widget.Look == WidgetLook.PresetSlot );

    private static bool Lit( Scenario s, string owner = "toolbar:slot:1" ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == owner )
        .Payload ).Checked == true;

    private static void ChangeStyle( Scenario s, string command )
    {
        object? value = command switch
        {
            "set_drawing_color" or "set_drawing_fill" => LocalIndicator.Blue,
            "set_drawing_thickness" => LocalIndicator.Width,
            "set_drawing_opacity" => LocalIndicator.Opacity,
            _ => null
        };

        s.Command( command, value );
    }

    private static void RestoreStyle( Scenario s, string command, Style style )
    {
        object? value = command switch
        {
            "set_drawing_color" => style.Stroke,
            "set_drawing_fill" => style.Fill,
            "set_drawing_thickness" => style.Width,
            "set_drawing_opacity" => style.Opacity,
            _ => null
        };

        s.Command( command == CommandNames.EnterPenMode ? "enter_rectangle_mode" : command, value );
    }
}

file static class LocalIndicator
{
    internal const int OutputWidth = 1920;

    internal const int OutputHeight = 1080;

    internal const int SmoothingPasses = 1;

    internal const int Sensitivity = 1;

    internal const int DetectionSection = 1;

    internal const int DetectionBars = 4;

    internal const float FontSize = 30;

    internal const float Width = 12;

    internal const float Opacity = 0.4f;

    internal const int PolygonSides = 8;

    internal const float PolygonSkew = 0.2f;

    internal const float RedactionStrength = 24;

    internal const float ShapeLeft = 250;

    internal const float ShapeTop = 250;

    internal const float ShapeRight = 400;

    internal const float ShapeBottom = 350;

    internal static readonly Rgba Blue = new( 64, 156, 255 );

    internal static readonly Style Style = new( Blue, Width, Blue, Opacity, LineCap.Square, LineJoin.Bevel );
}
