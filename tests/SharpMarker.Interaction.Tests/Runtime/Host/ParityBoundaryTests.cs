using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class ParityBoundaryTests
{
    [Fact]
    public void LimitsLastSceneDeletedRingAndLowestUnusedNameAreEnforced( )
    {
        // Deleting the live desktop's only page leaves an empty one in its place; that page does not count against the limit.
        var s = Scenario
            .Start( )
            .Command( CommandNames.DeleteScene );

        Assert.Single( s.Session.Document.Scenes );
        Assert.Single( s.Session.Document.DeletedScenes );
        for ( var index = 1; index < 100; index++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.DuplicateScene );

        Assert.Equal( 101, s.Session.Document.Scenes.Length );
        Assert.Equal( "Page limit of 100 reached", s.App.State.Notices.Text );
        for ( var index = 0; index < 12; index++ )
        {
            s.Command( CommandNames.DeleteScene );
        }

        Assert.Equal( 10, s.Session.Document.DeletedScenes.Length );
        s.Command( CommandNames.NewScene );
        Assert.Equal( "Page 90", s.Scene.Name );
    }

    [Fact]
    public void RenameCancelClickAwayAndSceneSwitchCancelCapturedStroke( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.RenameScene )
            .Text( "Canceled" )
            .Key( TestKeys.Escape );

        Assert.Equal( "Page 2", s.Scene.Name );
        s
            .Command( CommandNames.RenameScene )
            .Text( "Clicked away" )
            .Press( 790, 590 )
            .Release( );

        Assert.Equal( "Clicked away", s.Scene.Name );
        Assert.Empty( s.Scene.Shapes );
        s
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Command( CommandNames.PreviousScene )
            .Release( );

        Assert.Empty( s.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Null( s.App.Router.Captured );
        Assert.Null( s.App.State.Preview );
    }

    [Fact]
    public void SingleTextResizeKeepsOppositeCornerAndStrokeScalesProportionally( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s
            .Press( 250, 200 )
            .Move( 300, 220 )
            .Release( );

        var text = ( TextShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( 40, text.TextStyle.Size );
        Assert.Equal( new Point2( 200, 180 ), text.Placement.Origin );
        s
            .Command( CommandNames.ClearCanvas )
            .Command( CommandNames.EnterPenMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 300, 250 )
            .Move( 400, 280 )
            .Release( );

        var stroke = ( StrokeShape ) Assert.Single( s.Scene.Shapes );
        Assert.Equal( 2, stroke.Points[^1].X / stroke.Points[^1].Y );
    }

    [Fact]
    public void RawInkSnapshotsOnlyAtFrameAndCommittedHistoryNeverContainsTheDraft( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 );

        var committed = s.Session;
        var first = s.App.Build( );
        for ( var index = 1; index < 300; index++ )
        {
            s.Move( 200 + index, 200 + index / 3f );
        }

        Assert.Same( committed, s.Session );
        Assert.Contains( first, node => node.Payload is InkVisual );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        var frame = s.App.Build( );
        Assert.Same( committed, s.Session );
        Assert.Contains( frame, node => node.Payload is InkVisual );
        s.Release( );
        Assert.Equal( 1, s.UndoCount );
        Assert.Null( s.App.State.Preview );
    }

    [Fact]
    public void ColorSampleIsAnEffectAndCanceledPickerDropsItsLateResult( )
    {
        var s = Scenario.Start( );
        var tools = s.Session.Tools;
        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s
            .Press( 390, 310 )
            .Release( );

        var sample = Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        Assert.Equal( new Point2( 390, 310 ), sample.Point );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape )
            .Complete( sample, new Rgba( 1, 2, 3 ) );

        Assert.Same( tools, s.Session.Tools );
        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Contains( s.Effects, effect => effect is ReleaseOperationResult );
    }

    [Fact]
    public void ToolbarDisabledCompactStripAndStylePresetRestoreAreCatalogueDriven( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Enabled = false } } );
        var labels = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label );

        Assert.Contains( "Open command palette…", labels );
        Assert.Contains( "Review annotated screen PNG", labels );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKind.Slider } );
        var tools = s.Session.Tools;
        var id = s.App.State.StyleLibrary.Presets[0].Id;
        s.Command( CommandNames.ChooseStylePreset, id );
        Assert.Equal( 0.35f, s.Session.Tools.StyleFor( Tool.Pen )
            .Opacity );

        s.Command( CommandNames.ChooseStylePreset, id );
        Assert.Equal( tools, s.Session.Tools );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void ToolbarPreferencesPopupsNavigateAndEmitPersistenceEffects( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( TokenNames.Settings, new( 100, 50, 150, 84 ) );
        Assert.Contains( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Pen tool", Checked: true } );
        s.Key( TestKeys.End );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Exit overlay" } );
        s
            .Key( TestKeys.PageUp )
            .Key( TestKeys.Home )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        s.App.OpenToolbarMenu( "session", new( 100, 50, 150, 84 ) );
        s
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.False( s.App.State.Config.Session.RestoreOnStart );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration );
    }

    [Fact]
    public void PendingExportEscapePrecedesTypingButOtherKeysStillReachText( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.SaveCanvasPng )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "draft" );

        s.Key( TestKeys.Escape );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Contains( s.Effects, effect => effect is CancelOperation );
        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s
            .Complete( export, new OperationFailure( "Canceled" ) )
            .Key( TestKeys.Enter );

        Assert.Equal( "draft", (( TextShape ) Assert.Single( s.Scene.Shapes )).Text );
    }

    [Fact]
    public void StatusNoticesExpireWhileHiddenAndTypingBlocksDisallowedShortcuts( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleStatusBar )
            .Command( CommandNames.Undo );

        Assert.Contains( s.App.Build( ), node => node.Payload is StatusVisual { Notice: "Nothing to undo" } );
        s.Advance( 6001 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is StatusVisual );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "hi" )
            .Key( TestKeys.CtrlK )
            .Text( " there" );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s.Key( TestKeys.Enter );
        Assert.Equal( "hi there", (( TextShape ) Assert.Single( s.Scene.Shapes )).Text );
    }

    [Fact]
    public void BackgroundAndOrganizeCommandsCancelCapturedDraftBeforeChangingTheDocument( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Command( CommandNames.ToggleWhiteboard )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Equal( 0, s.UndoCount );
        s
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 250, 225 )
            .Move( 300, 275 )
            .Command( CommandNames.DuplicateSelected )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( new Point2( 200, 200 ), s.Scene.Shapes[0].Placement.Origin );
        Assert.Equal( 2, s.UndoCount );
        Assert.Null( s.App.Router.Captured );
    }
}
