using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotOptionsTests
{
    [Fact]
    public void ArrowOptionsAndLabelSizeAreRestoredForTheNextArrow( )
    {
        var tools = ToolSettings.Create( ) with
        {
            CurrentTool = Tool.Arrow,
            Arrow = new( ArrowStyle.Curved, ArrowHeads.Both, true, -0.4f, 45, 35 ),
            Text = new( "Monospace", 30, Italic: true )
        };

        var s = StartWith( tools );
        s.Command( PresetSlotCommands.Save( 1 ) );
        s.Command( CommandNames.ArrowStylePointy );
        s.Command( CommandNames.ArrowHeadsStart );
        s.Command( CommandNames.ToggleNumberedArrows );
        s.Command( PresetSlotCommands.Apply( 1 ) );
        s
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( );

        var arrow = Assert.IsType<ArrowShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( ArrowStyle.Curved, arrow.ArrowStyle );
        Assert.Equal( ArrowHeads.Both, arrow.Heads );
        Assert.Equal( -0.4f, arrow.Bend );
        Assert.Equal( 45, arrow.HeadLength );
        Assert.Equal( 35, arrow.HeadAngle );
        Assert.Equal( 30, s.Session.Tools.Text.Size );
        Assert.Equal( 18, arrow.LabelSize );
        Assert.NotNull( arrow.Label );
    }

    [Fact]
    public void PolygonAndRedactionSnapshotsKeepTheirGeometryOptions( )
    {
        var tools = ToolSettings.Create( ) with
        {
            CurrentTool = Tool.Polygon,
            Polygon = new( PolygonGeneratorKind.Regular, 8, 0.2f ),
            Redaction = new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, 24 )
        };

        var s = StartWith( tools );
        s.Command( CommandNames.ToggleWhiteboard );
        s.Command( PresetSlotCommands.Save( 1 ) );
        s.Command( CommandNames.EnterRedactionMode );
        s.Command( PresetSlotCommands.Save( 2 ) );
        s.Command( CommandNames.RedactionBlur );
        s.Command( CommandNames.EnterTriangleMode );
        s.Command( PresetSlotCommands.Apply( 1 ) );
        s
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( );

        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( tools.Polygon, polygon.Generator );
        Assert.Equal( 8, polygon.Vertices.Length );
        Assert.Equal( RedactionMode.Blur, s.Session.Tools.Redaction.Mode );

        s.Command( PresetSlotCommands.Apply( 2 ) );
        s
            .Press( 450, 250 )
            .Move( 600, 350 )
            .Release( );

        var redaction = Assert.IsType<RedactionShape>( s.Scene.Shapes[1] );
        Assert.Equal( RedactionMode.Pixelate, redaction.Mode );
        Assert.Equal( RedactionAreaKind.Ellipse, redaction.Area.Kind );
        Assert.Equal( 24, redaction.Strength );
    }

    [Fact]
    public void PixelEraserRestoresItsOwnDiameterAndLeavesThePenAlone( )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.EraserModePixel );
        s.Command( CommandNames.SetDrawingThickness, 32f );
        s.Command( PresetSlotCommands.Save( 5 ) );
        s.Command( CommandNames.EraserModeObject );
        s.Command( CommandNames.SetDrawingThickness, 10f );
        s.Command( CommandNames.EnterPenMode );
        var pen = s.Session.Tools.StyleFor( Tool.Pen );
        s.Command( PresetSlotCommands.Apply( 5 ) );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
        Assert.Equal( 32, s.Session.Tools.StyleFor( Tool.Eraser ).Width );
        Assert.Equal( pen, s.Session.Tools.StyleFor( Tool.Pen ) );
    }

    [Fact]
    public void AHighlighterWiderThanThePenLimitKeepsItsSavedWidth( )
    {
        var tools = ToolSettings.Create( thickness: 50 ) with { CurrentTool = Tool.Highlighter };
        var s = StartWith( tools );
        s.Command( PresetSlotCommands.Save( 3 ) );

        s.Command( CommandNames.EnterPenMode );

        s.Command( CommandNames.SetDrawingThickness, 6f );

        s.Command( PresetSlotCommands.Apply( 3 ) );

        s
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( );

        var stroke = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( StrokeKind.Highlighter, stroke.Kind );
        Assert.Equal( 125, stroke.Style.Width );
        Assert.Equal( tools.StyleFor( Tool.Highlighter ), stroke.Style );
    }

    [Fact]
    public void TextAndStickyNoteSettingsAreUsedByTheNextTypedShape( )
    {
        var tools = ToolSettings.Create( text: new( "Monospace", 32, 700, true, TextAlign.Right, true ) );
        var s = StartWith( tools );
        s.Command( CommandNames.EnterStickyNoteMode );
        s.Command( CommandNames.NoteColorPink );
        s.Command( PresetSlotCommands.Save( 4 ) );
        var color = s.App.State.NextNoteColor;
        s.Command( CommandNames.EnterTextMode );
        s.Command( CommandNames.NoteColorBlue );
        s.Command( PresetSlotCommands.Apply( 4 ) );
        s
            .Press( 300, 250 )
            .Release( )
            .Text( "note" )
            .Key( TestKeys.Enter );

        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( color, text.TextStyle.Background );
        Assert.Equal( tools.Text with { Background = color, Halo = false }, text.TextStyle );
    }

    [Fact]
    public void ShapePenKeepsItsSharedPenStyleSmoothingAndDetection( )
    {
        var tools = ToolSettings.Create( ) with { CurrentTool = Tool.ShapePen, SmoothingPasses = 1 };
        var config = new AppConfig { Drawing = new( ) { RecognitionSensitivity = 1 } };
        var s = Scenario.Start( config, Session.Create( ) with { Tools = tools } );
        s.Command( PresetSlotCommands.Save( 1 ) );
        s.Command( CommandNames.EnterPenMode );
        s.Command( CommandNames.SetColorBlue );
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { SmoothingPasses = 6, RecognitionSensitivity = 4 } } );
        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( Tool.ShapePen, s.Session.Tools.CurrentTool );
        Assert.Equal( tools.StyleFor( Tool.Pen ), s.Session.Tools.StyleFor( Tool.ShapePen ) );
        Assert.Equal( 1, s.Session.Tools.SmoothingPasses );
        Assert.Equal( 1, s.App.State.Config.Drawing.RecognitionSensitivity );
    }

    [Fact]
    public void SavingASelectedArrowUsesItsOptionsInsteadOfTheCurrentDefaults( )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.EnterArrowMode );
        s.Command( CommandNames.ArrowStyleCurved );
        s.Command( CommandNames.ArrowHeadsBoth );
        s
            .Press( 250, 250 )
            .Move( 400, 350 )
            .Release( );

        s.Command( CommandNames.ArrowStyleStandard );
        s.Command( CommandNames.EnterSelectMode );
        s.Command( CommandNames.SelectAllObjects );
        s.Command( PresetSlotCommands.Save( 3 ) );

        var slot = Assert.IsType<PresetSlot>( s.App.State.StyleLibrary.PresetSlots[2] );
        Assert.Equal( Tool.Arrow, slot.Tool );
        Assert.Equal( ArrowStyle.Curved, slot.Arrow!.Style );
        Assert.Equal( ArrowHeads.Both, slot.Arrow.Heads );
    }

    private static Scenario StartWith( ToolSettings tools ) => Scenario.Start( session: Session.Create( ) with { Tools = tools } );
}
