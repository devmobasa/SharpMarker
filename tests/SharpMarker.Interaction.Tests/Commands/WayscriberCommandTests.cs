using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber 0.9's actions: Pen feel steps, a fill toggle, and the canvas copied and saved at once.</summary>
public sealed class WayscriberCommandTests
{
    [Theory]
    [InlineData( CommandNames.IncreasePenSmoothing, 3, 4, "Smoothing: Strong (4/6)" )]
    [InlineData( CommandNames.DecreasePenSmoothing, 3, 2, "Smoothing: Light (2/6)" )]
    [InlineData( CommandNames.IncreasePenSmoothing, 6, 6, "Smoothing: Maximum (6/6)" )]
    [InlineData( CommandNames.DecreasePenSmoothing, 0, 0, "Smoothing: Off (0/6)" )]
    public void SmoothingStepsOneLevelSavesItAndNamesTheLevel( string command, int from, int to, string notice )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { SmoothingPasses = from } } )
            .Command( command );

        Assert.Equal( to, s.Session.Tools.SmoothingPasses );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( to, s.App.State.Config.Drawing.SmoothingPasses );
        Assert.Equal( from != to, s.Effects.OfType<SaveConfiguration>( ).Any( ) );
        Assert.Empty( s.App.Commands.Get( command ).Specification.DefaultBindings );
    }

    [Theory]
    [InlineData( CommandNames.IncreaseShapeRecognitionSensitivity, 3, 4, "Shape detection: Very forgiving (4/4)" )]
    [InlineData( CommandNames.DecreaseShapeRecognitionSensitivity, 3, 2, "Shape detection: Balanced (2/4)" )]
    [InlineData( CommandNames.IncreaseShapeRecognitionSensitivity, 4, 4, "Shape detection: Very forgiving (4/4)" )]
    [InlineData( CommandNames.DecreaseShapeRecognitionSensitivity, 0, 0, "Shape detection: Precise (0/4)" )]
    public void ShapeDetectionStepsOneLevelSavesItAndNamesTheLevel( string command, int from, int to, string notice )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { RecognitionSensitivity = from } } )
            .Command( command );

        Assert.Equal( to, s.App.State.Config.Drawing.RecognitionSensitivity );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( from != to, s.Effects.OfType<SaveConfiguration>( ).Any( ) );
    }

    [Fact]
    public void FillTurnsOnAndOffForTheNextShapesOfAFillableTool( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ToggleFill );

        Assert.NotNull( s.Session.Tools.StyleFor( Tool.Rectangle ).Fill );
        Assert.Equal( "Fill on", s.App.State.Notices.Text );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleFill ) );

        s.Command( CommandNames.ToggleFill );

        Assert.Null( s.Session.Tools.StyleFor( Tool.Rectangle ).Fill );
        Assert.Equal( "Fill off", s.App.State.Notices.Text );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleFill ) );
        Assert.Empty( s.App.Commands.Get( CommandNames.ToggleFill ).Specification.DefaultBindings );
    }

    [Fact]
    public void FillFillsTheSelectedShapeAsOneUndoableEdit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleFill );

        Assert.NotNull( Assert.Single( s.Scene.Shapes ).Style.Fill );
        Assert.Null( s.Session.Tools.StyleFor( Tool.Rectangle ).Fill );

        s.Command( CommandNames.Undo );

        Assert.Null( Assert.Single( s.Scene.Shapes ).Style.Fill );
    }

    [Fact]
    public void FillWaitsForADragUnderWaySoTheDragCannotUndoIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 360, 300 )
            .Move( 380, 320 )
            .Command( CommandNames.ToggleFill );

        Assert.Equal( "Finish the current operation first", s.App.State.Notices.Text );
        s.Release( );

        Assert.Null( Assert.Single( s.Scene.Shapes ).Style.Fill );
    }

    [Fact]
    public void FillChangesTheToolWhileSpotlightIsOnAndSaysSoTruthfully( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.ToggleFill );

        Assert.Equal( PresentationMode.Spotlight, s.App.PresentationMode );
        Assert.NotNull( s.Session.Tools.StyleFor( Tool.Rectangle ).Fill );
        Assert.Equal( "Fill on", s.App.State.Notices.Text );
    }

    [Fact]
    public void FillFollowsTheEditableShapesAndKeepsTheLockedWarning( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleFill )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 300 )
            .Move( 620, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleFill );

        Assert.All( s.Scene.Shapes, shape => Assert.NotNull( shape.Style.Fill ) );
        Assert.Equal( "Skipped 1 locked object(s).", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void FillFlipsWhatTheCheckboxAndMenuShowWhenTheSelectionsFillsDiffer( bool firstFilled )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode );
        foreach ( var (x, filled) in new[] { (300, firstFilled), (500, !firstFilled) } )
        {
            if ( s.App.Widgets.IsChecked( CommandNames.ToggleFill ) != filled )
            {
                s.Command( CommandNames.ToggleFill );
            }

            s
                .Press( x, 300 )
                .Move( x + 120, 380 )
                .Release( );
        }

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );
        var shown = FillCheckbox( s );
        Assert.Equal( shown, s.App.Widgets.IsChecked( CommandNames.ToggleFill ) );

        s.Command( CommandNames.ToggleFill );

        Assert.All( s.Scene.Shapes, shape => Assert.Equal( !shown, shape.Style.Fill is not null ) );
        Assert.Equal( !shown, FillCheckbox( s ) );
        Assert.Equal( !shown, s.App.Widgets.IsChecked( CommandNames.ToggleFill ) );
    }

    [Fact]
    public void FillKeepsTheLockedWarningWhenTheSameWarningRepeats( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 300 )
            .Move( 420, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 300 )
            .Move( 620, 380 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ToggleFill );
        Assert.Equal( "Skipped 1 locked object(s).", s.App.State.Notices.Text );

        s.Command( CommandNames.ToggleFill );

        Assert.All( s.Scene.Shapes, shape => Assert.Null( shape.Style.Fill ) );
        Assert.Equal( "Skipped 1 locked object(s).", s.App.State.Notices.Text );
    }

    [Fact]
    public void FillSaysWhereItAppliesWhenTheToolHasNoFill( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterPenMode );

        var tools = s.Session.Tools;
        s.Command( CommandNames.ToggleFill );

        Assert.Same( tools, s.Session.Tools );
        Assert.Equal( "Fill applies to rectangles, ellipses, polygons, callouts and Shape Pen shapes", s.App.State.Notices.Text );
    }

    [Fact]
    public void CopyAndSaveAsksForTheCanvasOnTheClipboardAndInAFile( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.CopyAndSaveCanvasPng );

        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        Assert.False( export.Annotated );
        Assert.True( export.Clipboard );
        Assert.True( export.AlsoSave );
        Assert.False( Assert.Single( Scenario
                .Start( size: new( 1920, 1080 ) )
                .Command( CommandNames.CopyCanvasPng )
                .Effects.OfType<ExportCanvas>( ) )
            .AlsoSave );
    }

    /// <summary>The toolbar's Fill checkbox as it shows now.</summary>
    private static bool FillCheckbox( Scenario s )
    {
        _ = s.App.Build( );
        var toolbar = Assert.IsAssignableFrom<WidgetSurface>( s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Toolbar ) );

        return Assert.IsType<Toggle>( toolbar.Layout.Find( "fill" )?.Widget ).Checked;
    }
}
