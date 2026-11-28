using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ResetToolDefaultsTests
{
    [Fact]
    public void ResetPutsEveryToolAndRecentColoursBackAtOnceWithoutChangingDrawingsOrHistory( )
    {
        var config = new AppConfig { Drawing = new( ) { DefaultColor = "green", DefaultThickness = 17, FontSize = 37, SmoothingPasses = 2 } };
        var s = Changed( config )
            .Press( 300, 300 )
            .Move( 400, 400 )
            .Release( );
        var document = s.Session.Document;
        var histories = s.Session.Histories;

        s.Command( CommandNames.ClearSavedToolState );

        Assert.Same( document, s.Session.Document );
        Assert.Same( histories, s.Session.Histories );
        Assert.Empty( s.Session.RecentColors );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( 37, s.Session.Tools.Text.Size );
        Assert.Equal( 2, s.Session.Tools.SmoothingPasses );
        Assert.Equal( new ArrowDefaults( ), s.Session.Tools.Arrow );
        Assert.Equal( new PolygonGenerator( PolygonGeneratorKind.Regular, 5 ), s.Session.Tools.Polygon );
        Assert.Equal( new RedactionDefaults( ), s.Session.Tools.Redaction );
        Assert.Null( s.Session.Tools.LastFill );
        foreach ( var tool in Enum.GetValues<Tool>( ).Where( tool => tool != Tool.Highlighter ) )
        {
            Assert.Equal( DrawingColors.Named( "green" ), s.Session.Tools.StyleFor( tool ).Stroke );
        }

        Assert.Equal( 17, s.Session.Tools.StyleFor( Tool.Pen ).Width );
        Assert.Equal( 42.5f, s.Session.Tools.StyleFor( Tool.Highlighter ).Width );
        Assert.Equal( "Tool defaults reset to configuration defaults; drawings were preserved", s.App.State.Notices.Text );

        s.Command( CommandNames.Undo );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 17, s.Session.Tools.StyleFor( Tool.Pen ).Width );
    }

    [Fact]
    public void ActiveDrawingTextAndCompanionWorkRefuseReset( )
    {
        var s = Changed( )
            .Press( 300, 300 )
            .Move( 350, 350 );

        var tools = s.Session.Tools;
        s.Command( CommandNames.ClearSavedToolState );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );

        s
            .Release( )
            .Command( CommandNames.EnterTextMode )
            .Press( 400, 300 )
            .Release( )
            .Text( "draft" );

        tools = s.Session.Tools;
        s.Command( CommandNames.ClearSavedToolState );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( "Finish typing first", s.App.State.Notices.Text );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.OpenConfigurator );

        tools = s.Session.Tools;
        s.Command( CommandNames.ClearSavedToolState );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );
    }

    [Fact]
    public void ResetForgetsThePresetSnapshotSoTogglingAPresetCannotRestoreOldDefaults( )
    {
        var s = Changed( )
            .Command( CommandNames.ChooseStylePreset );
        Assert.NotNull( s.App.State.StyleLibrary.ChosenPreset );

        s.Command( CommandNames.ClearSavedToolState );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( 6, s.Session.Tools.StyleFor( Tool.Pen ).Width );
    }

    [Fact]
    public void ResetClearsTheSelectionLikeChoosingPenSoApplyingASlotCannotRestyleIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterHighlighterMode )
            .Command( PresetSlotCommands.Save( 1 ) )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 260, 260 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 200, 220 )
            .Release( );
        var drawn = s.Scene.Shapes;
        Assert.False( s.App.State.Selection.IsEmpty );

        s.Command( CommandNames.ClearSavedToolState );

        Assert.True( s.App.State.Selection.IsEmpty );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( drawn, s.Scene.Shapes );
        Assert.Equal( Tool.Highlighter, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void ResetInPassthroughIsTheChoiceThatOutlastsPassthrough( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.EnterHighlighterMode );
        s.Command( CommandNames.TogglePassthrough );
        Assert.True( s.App.Passthrough );

        s.Command( CommandNames.ClearSavedToolState );
        s.Command( CommandNames.TogglePassthrough );

        Assert.False( s.App.Passthrough );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    private static Scenario Changed( AppConfig? config = null )
    {
        var session = Session.Create( );
        var tools = ToolSettings.Create( 4 ) with
        {
            CurrentTool = Tool.Ellipse,
            SmoothingPasses = 0,
            Polygon = new( PolygonGeneratorKind.Triangle, 3 ),
            Arrow = new( ) { Heads = ArrowHeads.Both },
            Redaction = new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, 30 ),
            LastFill = DrawingColors.Named( "blue" )
        };

        return Scenario.Start( config, session with { Tools = tools, RecentColors = [DrawingColors.Named( "blue" )] } );
    }
}
