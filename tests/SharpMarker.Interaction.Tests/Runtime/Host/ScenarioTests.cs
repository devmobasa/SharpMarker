using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ScenarioTests
{
    [Fact]
    public void DrawingDisplayListIsStableData( )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Visible = false } } )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        GoldenFile.AssertMatches( s.DisplayText( ), nameof( ScenarioTests ) );
    }

    [Fact]
    public void ToolbarDisplayListIsStableData( )
    {
        var text = Scenario
            .Start( )
            .DisplayText( );

        GoldenFile.AssertMatches( text, nameof( ScenarioTests ) );
    }

    [Theory]
    [InlineData( 73 )]
    [InlineData( 991 )]
    [InlineData( 2026 )]
    public void RandomStreamsNeverThrowAndFocusLossAlwaysReleasesCapture( int seed )
    {
        var random = new Random( seed );
        var s = Scenario.Start( );
        for ( var index = 0; index < 1500; index++ )
        {
            switch ( random.Next( 9 ) )
            {
                case 0:
                    s.Press( random.Next( 800 ), random.Next( 600 ) );

                    break;
                case 1:
                    s.Move( random.Next( 800 ), random.Next( 600 ) );

                    break;
                case 2:
                    s.Release( );

                    break;
                case 3:
                    s.Key( TestKeys.Escape );

                    break;
                case 4:
                    s.Scroll( random.Next( -2, 3 ) );

                    break;
                case 5:
                    s.Key( TestKeys.CtrlZ );

                    break;
                case 6:
                    s.Key( TestKeys.F3 );

                    break;
                case 7:
                    s.Text( "sample" );

                    break;
                default:
                    s.Advance( 16 );

                    break;
            }

            if ( s.HeldButtons == PointerButtons.None )
            {
                Assert.Null( s.App.Router.Captured );
            }

            if ( index % 50 == 0 )
            {
                var keys = s
                    .App.Build( )
                    .Select( node => node.Key )
                    .ToArray( );

                Assert.Equal( keys.Length, keys
                    .Distinct( )
                    .Count( ) );
            }
        }

        s
            .Send( new FocusChanged( 200_000, true, true, false ) )
            .Release( );

        Assert.Null( s.App.Router.Captured );
        Assert.Null( s.App.State.PreviewTools );
    }

    [Fact]
    public void ExportRetainsItsOriginSnapshotAndTimeoutRemovesBlockingProgress( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 )
            .Release( )
            .Command( CommandNames.SaveCanvasPng );

        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.RenameScene, "Second" );

        Assert.Equal( "Page 1", export.Snapshot.Document.Scenes.First( scene => scene.Id == export.Scene )
            .Name );

        Assert.Single( export.Snapshot.Document.Scenes[0].Shapes );
        s
            .Command( CommandNames.ImportImageScene )
            .Advance( 30_001 );

        Assert.DoesNotContain( "import", s.Surfaces );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Import ) );
        Assert.Contains( s.Effects, effect => effect is CancelOperation );
    }

    [Fact]
    public void PaletteIsCatalogDrivenAndOutsideDismissalNeverDraws( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "line tool" )
            .Key( TestKeys.Enter );

        Assert.Equal( Tool.Line, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Press( 790, 590 )
            .Release( );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Null( s.App.Router.Captured );
    }

    [Fact]
    public void MenuSubpaneEscapeReturnsToRootAndSceneListSelectsRows( )
    {
        var s = Scenario
            .Start( )
            .Press( 400, 300, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        var tool = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Opens: true, Label: "Tool" } ).Bounds.Center;

        s
            .Press( tool.X, tool.Y )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "menu:submenu" );
        s.Key( TestKeys.Escape );
        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        s
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Key( TestKeys.F3 )
            .Key( TestKeys.F3, pressed: false )
            .Key( TestKeys.Right )
            .Key( TestKeys.Enter );

        Assert.Equal( "Page 2", s.Scene.Name );
    }
}
