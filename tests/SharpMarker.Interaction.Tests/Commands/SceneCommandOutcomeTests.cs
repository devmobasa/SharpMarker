using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Scene and session commands reorder, list, add and save scenes.</summary>
public sealed class SceneCommandOutcomeTests
{
    [Theory]
    [InlineData( CommandNames.MoveSceneEarlier, "Ctrl+Shift+PageUp", new[] { "Page 2", "Page 1", "Page 3" }, "Already at the first page" )]
    [InlineData( CommandNames.MoveSceneLater, "Ctrl+Shift+PageDown", new[] { "Page 1", "Page 3", "Page 2" }, "Already at the last page" )]
    public void MoveSceneKeyMovesTheActiveSceneOneStepWithoutWrapping( string command, string key, string[] moved, string refusal )
    {
        var s = ThreeScenes( );
        var active = s.Scene.Id;

        s.PressDefaultKey( command, key );

        Assert.Equal( moved, SceneNames( s ) );
        Assert.Equal( active, s.Scene.Id );

        s.PressDefaultKey( command, key );

        Assert.Equal( moved, SceneNames( s ) );
        Assert.Equal( active, s.Scene.Id );
        Assert.Equal( refusal, s.App.State.Notices.Text );
    }

    [Fact]
    public void CtrlShiftBOpensTheBoardsPanelWithEveryPageOfTheBoardAndASecondPressClosesIt( )
    {
        var s = ThreeScenes( );

        s.PressDefaultKey( CommandNames.ToggleSceneList, "Ctrl+Shift+B" );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        var labels = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Select( visual => visual.Label )
            .ToArray( );

        foreach ( var name in new[] { "Page 1", "Page 2", "Page 3" } )
        {
            Assert.Contains( labels, label => label.Contains( name, StringComparison.Ordinal ) );
        }

        s.PressDefaultKey( CommandNames.ToggleSceneList, "Ctrl+Shift+B" );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>F3 is Peek at boards' key now: tapped, it opens the boards panel as it always has, and pressed again it closes the panel.</summary>
    [Fact]
    public void F3TappedOpensTheBoardsPanelAndASecondPressClosesIt( )
    {
        var s = ThreeScenes( );

        s
            .PressDefaultKey( CommandNames.PeekBoards, "F3" )
            .Key( TestKeys.F3, pressed: false );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        s
            .Key( TestKeys.F3 )
            .Key( TestKeys.F3, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    /// <summary>A picture page never stands over the live desktop: pasted on Overlay, it goes on Whiteboard and is shown there.</summary>
    [Fact]
    public void CtrlShiftVReadsAClipboardPngAndAddsItAsAPicturePageOnWhiteboard( )
    {
        var s = ThreeScenes( );
        var origin = s.Scene.Id;

        s.PressDefaultKey( CommandNames.PasteImageScene, "Ctrl+Shift+V" );

        var read = Assert.Single( s.Effects.OfType<ClipboardRead>( ) );
        Assert.Equal( ["image/png"], read.Mimes );
        Assert.Contains( "import", s.Surfaces );

        var asset = new AssetInfo( new( new string( 'e', 64 ) ), "image/png", 400, 200, 10 );
        s.Complete( read, new ImportedImage( asset, new byte[] { 1, 2, 3 }, "Pasted image" ) );

        Assert.Equal( ["Page 1", "Page 2", "Page 3", "Pasted image"], SceneNames( s ) );
        Assert.NotEqual( origin, s.Scene.Id );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Equal( "Pasted image", s.Scene.Name );
        Assert.Equal( asset.Id, Assert.IsType<ImageBackground>( s.Scene.Background )
            .Asset );

        Assert.Equal( asset.Id, Assert.Single( s.Effects.OfType<InstallImageAsset>( ) )
            .Asset );

        Assert.DoesNotContain( "import", s.Surfaces );
    }

    [Fact]
    public void SaveSessionNowRequestsAnImmediateSaveOfTheCurrentSession( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Move( 260, 240 )
            .Release( );

        s.RunById( CommandNames.SaveSession );

        var save = Assert.Single( s.Effects.OfType<SaveSession>( ) );
        Assert.Same( s.Session, save.Snapshot );
        Assert.Single( save.Snapshot.Document.Scenes[0].Shapes );
    }

    [Fact]
    public void SaveSessionNowIsRefusedWhenSessionSavingIsDisabled( )
    {
        var s = Scenario.Start( new AppConfig { Session = new( ) { Save = false } } );

        s.RunById( CommandNames.SaveSession );

        Assert.Empty( s.Effects.OfType<SaveSession>( ) );
        Assert.Equal( "Session saving is disabled", s.App.State.Notices.Text );
    }

    // Scene 2 is active between two neighbours, so it can move in either direction once.
    private static Scenario ThreeScenes( ) => Scenario
        .Start( )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.PreviousScene );

    private static string[] SceneNames( Scenario s ) => [.. s.Session.Document.Scenes.Select( scene => scene.Name )];
}
