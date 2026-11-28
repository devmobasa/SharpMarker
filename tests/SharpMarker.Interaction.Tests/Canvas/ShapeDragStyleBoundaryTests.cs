using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapeDragStyleBoundaryTests
{
    [Theory]
    [InlineData( Modifiers.Alt )]
    [InlineData( Modifiers.Super )]
    [InlineData( Modifiers.Ctrl | Modifiers.Alt )]
    [InlineData( Modifiers.Ctrl | Modifiers.Super )]
    public void AltAndSuperDoNotBecomePlainColourKeys( Modifiers mods )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.SetColorGreen );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 );
        s.Send( new KeyEvent( 0, KeyCode.R, "", true, false, mods ) ).Release( );

        Assert.Equal( DrawingColors.Named( "green" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );
        Assert.Equal( DrawingColors.Named( "green" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
    }

    [Fact]
    public void CtrlBOutsideADragStillOpensTheBlackboard( )
    {
        var s = Scenario.StartCanvas( ).Key( TestKeys.CtrlB );

        Assert.Equal( new Rgba( 12, 13, 16 ), s.App.State.Backdrop.Color );
        Assert.Equal( DrawingColors.Named( "white" ), s.Session.Tools.StyleFor( Tool.Pen ).Stroke );
    }

    [Fact]
    public void ModifiedColourKeysDuringFreehandKeepTheirExistingCommands( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.SetColorGreen );
        s.Press( 300, 300 ).Move( 420, 380 ).Key( TestKeys.CtrlB ).Release( );

        Assert.Equal( new Rgba( 12, 13, 16 ), s.App.State.Backdrop.Color );
        Assert.DoesNotContain( s.Scene.Shapes, shape => shape.Style.Stroke == DrawingColors.Named( "blue" ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterObjectEraserMode )]
    public void ASecondaryShapeDragChangesDrawingWidthEvenWithTextOrEraserSelected( string selected )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Line } } } };
        var s = Scenario.StartCanvas( config ).Command( selected );
        var eraserWidth = s.Session.Tools.StyleFor( Tool.Eraser ).Width;
        var tool = s.Session.Tools.CurrentTool;
        s.Press( 300, 300, button: MouseButton.Right ).Move( 420, 380 ).Key( "Ctrl+Shift++" ).Scroll( 1, Modifiers.Shift );
        var preview = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<LineShape>( ) );
        Assert.Equal( 9.45f, preview.Style.Width, 3 );
        Assert.Equal( 9.45f, s.Session.Tools.StyleFor( Tool.Pen ).Width, 3 );
        Assert.Equal( eraserWidth, s.Session.Tools.StyleFor( Tool.Eraser ).Width );
        Assert.Equal( 20, s.Session.Tools.Text.Size );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );

        s.Release( button: MouseButton.Right );
        Assert.Equal( preview, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void AGeneratedPolygonMappingRestylesEvenWhenTheSelectedGeneratorIsFreeform( )
    {
        var config = new AppConfig { Drawing = new( ) { CtrlDragTool = DragTool.Polygon } };
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { Polygon = new( PolygonGeneratorKind.Freeform ) } };
        var s = Scenario.StartCanvas( config, session );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 ).Key( "Ctrl+B" ).Scroll( 1 ).Release( );

        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( PolygonGeneratorKind.Regular, polygon.Generator.Kind );
        Assert.Equal( DrawingColors.Named( "blue" ), polygon.Style.Stroke );
        Assert.Equal( 7, polygon.Style.Width );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void RedactionDragKeysAndWheelChangeStrengthWithoutChangingWidth( bool mapped, bool wheel )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Redaction } } } };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.RedactionSecure );
        if ( !mapped )
        {
            s.Command( CommandNames.EnterRedactionMode );
        }

        var button = mapped ? MouseButton.Right : MouseButton.Left;
        var strength = s.Session.Tools.Redaction.Strength;
        s.Press( 300, 300, button: button ).Move( 420, 380 );
        var initial = RedactionPreview( s );
        if ( wheel )
        {
            s.Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );
        }
        else
        {
            s.Key( "Ctrl+Shift++" );
        }

        Assert.Equal( strength + 1, s.Session.Tools.Redaction.Strength );
        Assert.Equal( strength + 1, RedactionPreview( s ).Strength );

        s.Key( "Ctrl+Shift+-" );
        Assert.Equal( strength, RedactionPreview( s ).Strength );

        s.Scroll( 1, Modifiers.Ctrl | Modifiers.Shift ).Key( "Ctrl+Shift+B" );
        var draft = RedactionPreview( s );
        Assert.Equal( strength + 1, s.Session.Tools.Redaction.Strength );
        Assert.Equal( strength + 1, draft.Strength );
        Assert.Equal( initial.Style, draft.Style );
        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 20, s.Session.Tools.Text.Size );

        s.Release( button: button );
        Assert.Equal( draft, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void RestylingFollowsConfiguredPlainBindingsAndLeavesUnrelatedModifiedKeysAlone( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.StyleSetColorRed ), ["J"] ) };
        var s = Scenario.StartCanvas( config ).Command( CommandNames.SetColorGreen );
        s.Press( 300, 300, Modifiers.Ctrl ).Move( 420, 380 ).Key( "Ctrl+J" ).Release( );

        Assert.Equal( DrawingColors.Named( "red" ), Assert.Single( s.Scene.Shapes ).Style.Stroke );
        s.Press( 450, 300, Modifiers.Ctrl ).Move( 550, 380 ).Key( TestKeys.F1 );
        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
    }

    [Fact]
    public void CtrlShiftWheelWithoutADrawingMappingKeepsTextSize( )
    {
        var config = new AppConfig { Drawing = new( ) { CtrlShiftDragTool = DragTool.Select } };
        var s = Scenario.StartCanvas( config ).Move( 300, 300 ).Scroll( 1, Modifiers.Ctrl | Modifiers.Shift );

        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 22.45f, s.Session.Tools.Text.Size, 3 );
    }

    private static RedactionShape RedactionPreview( Scenario s )
    {
        var document = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<DocumentVisual>( ) );

        return Assert.IsType<RedactionShape>( document.Draft );
    }
}
