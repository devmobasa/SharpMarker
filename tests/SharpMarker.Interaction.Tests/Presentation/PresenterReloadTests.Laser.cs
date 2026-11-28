using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PresenterReloadTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ThePresenterLaserLeavesSelectForPenOnEntryAndReloadAndDrawsAfterLeaving( bool reload )
    {
        var behavior = reload ? PresenterToolBehavior.Keep : PresenterToolBehavior.Laser;
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = behavior } } )
            .Command( CommandNames.EnterSelectMode );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        s.Command( CommandNames.TogglePresenterMode );

        if ( reload )
        {
            Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
            Assert.Equal( PresentationMode.None, s.App.PresentationMode );
            SetBehavior( s, PresenterToolBehavior.Laser );
        }

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        s
            .Press( 300, 250 )
            .Move( 450, 350 )
            .Release( );

        Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void AReloadFromSelectAppliesDrawingSettingsAndThePresenterLaserTogether( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Keep } } )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.TogglePresenterMode );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with
        {
            Overlay = config.Overlay with { PresenterToolBehavior = PresenterToolBehavior.Laser },
            Drawing = config.Drawing with { FontSize = ReloadedFontSize, MinThickness = ReloadedMinimumWidth, MaxThickness = ReloadedMaximumWidth }
        } );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( 48, s.Session.Tools.Text.Size );
        Assert.Equal( 8, s.Session.Tools.MinThickness );
        Assert.Equal( 12, s.Session.Tools.MaxThickness );
        Assert.Equal( 8, s.Session.Tools.StyleFor( Tool.Pen ).Width );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Press( 300, 250 )
            .Move( 450, 350 )
            .Release( );

        var stroke = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 8, stroke.Style.Width );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void AReloadThatTurnsThePresenterLaserOnCommitsTheOpenEditorWithUndo( string command )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode )
            .Command( command )
            .Press( 300, 250 )
            .Release( )
            .Text( "Unfinished" );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        var outcome = SetBehavior( s, PresenterToolBehavior.Laser );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Contains( outcome.Effects, effect => effect is EnableTextInput { CursorRect: null } );
        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( "Unfinished", text.Text );
        Assert.Equal( command == CommandNames.EnterStickyNoteMode, text.TextStyle.Background is not null );
        Assert.Equal( 1, s.UndoCount );

        s.Command( CommandNames.Undo );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    private const int ReloadedFontSize = 48;

    private const int ReloadedMinimumWidth = 8;

    private const int ReloadedMaximumWidth = 12;
}
