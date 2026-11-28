using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SceneViewportTests
{
    /// <summary>An explicit launch mode opens its board; a picture page shown before stays as it was, on its own board.</summary>
    [Theory]
    [InlineData( "overlay" )]
    [InlineData( "whiteboard" )]
    [InlineData( "blackboard" )]
    public void ExplicitLaunchModeOpensItsBoardAndLeavesAPicturePageAsItWas( string mode )
    {
        var image = new ImageBackground( new( new string( 'a', 64 ) ) ) { Frame = new( 20, 30, 220, 130 ) };
        var session = Session.Create( "Image" );
        session = (session with
        {
            Document = session.Document with { Assets = session.Document.Assets.Add( image.Asset, new( image.Asset, "image/png", 200, 100, 10 ) ) }
        }).WithPages( [session.Document.Scenes[0] with { Background = image }] );

        var picture = session.Document.Active;
        var s = Scenario.Start( session: session );
        s.App.ApplyStart( mode );
        Assert.Equal( new BoardId( mode ), s.Scene.Board );
        Assert.Same( picture, s.Session.Document.Scenes.Single( page => page.Id == picture.Id ) );
    }

    [Fact]
    public void SceneSwitchKeepsGlobalDefaultsCommitsNewTextCancelsExistingAndPreservesHistory( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "saved" )
            .Command( CommandNames.NewScene );

        var first = s.Session.Document.Scenes[0];
        var original = Assert.Single( first.Shapes );
        s
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.EditSelectionText )
            .Text( " discarded" );

        s.Command( CommandNames.NextScene );
        Assert.Equal( original, s
            .Session.Document.Scenes[0]
            .Shapes[0] );

        Assert.Empty( s.App.State.Selection );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        s
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.Undo );

        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void BoardHistoryDuplicateDeleteRestoreAndRenameUseTheRealRouter( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleBlackboard )
            .Press( 200, 200 )
            .Release( );

        var original = s.Scene;
        s.Command( CommandNames.DuplicateScene );
        Assert.Equal( "Page 1 copy", s.Scene.Name );
        Assert.Empty( s.Session.Histories[s.Scene.Id].Undo );
        Assert.NotEqual( original.Shapes[0].Id, s.Scene.Shapes[0].Id );
        s
            .Command( CommandNames.RenameScene )
            .Text( "  Example  " )
            .Key( TestKeys.Enter );

        Assert.Equal( "Example", s.Scene.Name );
        var id = s.Scene.Id;
        s
            .Command( CommandNames.DeleteScene )
            .Command( CommandNames.RestoreDeletedScene );

        Assert.Equal( id, s.Scene.Id );
        Assert.Equal( "Example", s.Scene.Name );
        s
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.Undo )
            .Command( CommandNames.Undo );

        Assert.IsType<InheritBackground>( s.Scene.Background );
    }

    [Fact]
    public void ZoomAnchorsClampsLocksResetsAndRejectsStaleCaptures( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 300 )
            .Command( CommandNames.ZoomIn );

        var effect = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( new Point2( 400, 300 ), s.App.State.Viewport.ToScene( new Point2( 400, 300 ) ) );
        s.Command( CommandNames.RefreshZoomCapture );
        var newer = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        var image = new FrozenBackground( new( new string( 'a', 64 ) ), true );
        s.Complete( effect, new FrozenCaptured( s.Scene.Id, image, new byte[] { 1 } ) );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, item => item is ReleaseOperationResult );
        s.Complete( newer, new FrozenCaptured( s.Scene.Id, image, new byte[] { 1 } ) );
        Assert.Equal( image, s.App.State.Viewport.Frozen );
        s.Command( CommandNames.ToggleZoomLock );
        var pan = s.App.State.Viewport.Pan;
        s
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 500, 400 )
            .Release( button: MouseButton.Middle );

        Assert.Equal( pan, s.App.State.Viewport.Pan );
        s.Key( TestKeys.Escape );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Null( s.App.State.Viewport.Frozen );
        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ZoomIn );

        Assert.Equal( 2, s
            .Effects.OfType<CaptureBackground>( )
            .Count( ) );

        s.App.ResizeViewport( new( 640, 480 ) );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
    }

    [Fact]
    public void FrozenPixelsPublishOnlyForTheActiveZoomAndRefreshRetiresThem( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        var operation = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var background = new FrozenBackground( new( new string( 'b', 64 ) ), true );
        var payload = new FrozenCaptured( s.Scene.Id, background, new byte[] { 1, 2, 3 } );
        s.Complete( operation, payload );
        Assert.Equal( background, s.App.State.Viewport.Frozen );
        var installed = Assert.Single( s.Effects.OfType<InstallFrozenAsset>( ) );
        Assert.Equal( payload.Png, installed.Png );
        s.Command( CommandNames.RefreshZoomCapture );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
        var refresh = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        s
            .Command( CommandNames.ResetZoom )
            .Complete( refresh, payload );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Single( s.Effects.OfType<InstallFrozenAsset>( ) );
    }

    [Fact]
    public void ZoomingOutToOneRetiresTheFrozenAsset( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        var operation = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( operation, new FrozenCaptured( s.Scene.Id, new( new( new string( 'd', 64 ) ), true ), new byte[] { 1 } ) );
        var before = s
            .Effects.OfType<ClearFrozenAsset>( )
            .Count( );

        s.Command( CommandNames.ZoomOut );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Equal( before + 1, s
            .Effects.OfType<ClearFrozenAsset>( )
            .Count( ) );
    }

    [Fact]
    public void ASceneChangeRejectsThePreviousScenesFrozenPixels( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        var operation = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var payload = new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } );
        s
            .Command( CommandNames.NewScene )
            .Complete( operation, payload );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Empty( s.Effects.OfType<InstallFrozenAsset>( ) );
    }

    [Fact]
    public void FrozenCaptureFinishingBeforeFourSecondsIsStillAccepted( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        var operation = Assert.Single( scenario.Effects.OfType<CaptureBackground>( ) );
        scenario.Advance( 3999 );
        var frozen = new FrozenBackground( new( new string( 'c', 64 ) ), true );
        scenario.Complete( operation, new FrozenCaptured( scenario.Scene.Id, frozen, new byte[] { 1 } ) );
        Assert.Equal( frozen, scenario.App.State.Viewport.Frozen );
    }

    [Fact]
    public void AdmittedImportCreatesOneSceneAndPublishesItsPixelsOnlyAfterAcceptance( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ImportImageScene );

        var operation = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) ).Operation;

        var asset = new AssetInfo( new( new string( 'a', 64 ) ), "image/png", 40, 20, 3 );
        var payload = new ImportedImage( asset, new byte[] { 1, 2, 3 }, "Imported" );
        s.Complete( operation, OperationCompletion.Of( payload ) );
        Assert.Equal( 2, s.Session.Document.Scenes.Length );
        Assert.Equal( new ImageBackground( asset.Id ) { Frame = new( 0, 100, 800, 500 ) }, s.Scene.Background );
        Assert.Single( s.Effects.OfType<InstallImageAsset>( ) );
        Assert.DoesNotContain( "import", s.Surfaces );
        s.Command( CommandNames.ImportImageScene );
        var second = s
            .Effects.OfType<OpenFileDialog>( )
            .Last( ).Operation;

        s
            .Key( TestKeys.Escape )
            .Complete( second, OperationCompletion.Of( payload ) );

        Assert.Equal( 2, s.Session.Document.Scenes.Length );
        Assert.Single( s.Effects.OfType<InstallImageAsset>( ) );
    }

    [Fact]
    public void ImportPreservesTextBeingWrittenInThePreviousScene( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "keep me" );

        var first = s.Scene.Id;
        s
            .Key( TestKeys.Enter )
            .Command( CommandNames.ImportImageScene );

        var dialog = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.Complete( dialog, new ImportedImage( new( new( new string( 'b', 64 ) ), "image/png", 1, 1, 1 ), new byte[] { 1 }, "PNG" ) );
        Assert.Equal( "keep me", Assert.IsType<TextShape>( Assert.Single( s.Session.Document.Scenes.First( scene => scene.Id == first )
                .Shapes ) )
            .Text );
    }

    [Fact]
    public void RetryReplacesPixelsWithoutAddingASceneOrAnUndoStepAndRejectsOtherScenes( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ImportImageScene );

        var asset = new AssetInfo( new( new string( 'c', 64 ) ), "image/png", 1, 1, 1 );
        var import = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        s.Complete( import, new ImportedImage( asset, new byte[] { 1 }, "Image" ) );
        var existing = s.Scene.Id;
        s.Command( CommandNames.RetrySceneImage );
        var retry = s
            .Effects.OfType<LoadImage>( )
            .Last( );

        var before = s.Session;
        s.Complete( retry, new ImportedImage( asset, new byte[] { 1 }, "Image", existing ) );
        Assert.Same( before, s.Session );
        Assert.Equal( 2, s
            .Effects.OfType<InstallImageAsset>( )
            .Count( ) );

        s.Command( CommandNames.RetrySceneImage );
        retry = s
            .Effects.OfType<LoadImage>( )
            .Last( );

        s
            .Command( CommandNames.NewScene )
            .Complete( retry, new ImportedImage( asset, new byte[] { 1 }, "Image", existing ) );

        Assert.Equal( 3, s.Session.Document.Scenes.Length );
        Assert.Equal( 2, s
            .Effects.OfType<InstallImageAsset>( )
            .Count( ) );
    }

    [Fact]
    public void ModalImportCancellationHoldsItsSlotUntilWorkerAcknowledges( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ImportImageScene );

        var operation = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) ).Operation;

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.ImportImageScene );

        Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        Assert.Contains( "import", s.Surfaces );
        s.Complete( operation, OperationCompletion<ImportedImage>.Failed( "Canceled" ) );
        Assert.DoesNotContain( "import", s.Surfaces );
        s.Command( CommandNames.ImportImageScene );
        Assert.Equal( 2, s
            .Effects.OfType<OpenFileDialog>( )
            .Count( ) );
    }
}
