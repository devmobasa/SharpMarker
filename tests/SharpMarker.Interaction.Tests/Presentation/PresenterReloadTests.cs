using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Presenter reloads end drafts when the lock turns on and otherwise follow normal capture and editor reload behavior.</summary>
public sealed partial class PresenterReloadTests
{
    [Fact]
    public void AReloadThatLocksAHandChosenPointerEndsTheFreeformDraftBeforeEnter( )
    {
        var s = HandChosenPointer( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Press( 450, 250 )
            .Release( )
            .Press( 450, 350 )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "polygon-draft" );

        Lock( s );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "polygon-draft" );
        s.Key( TestKeys.Enter );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void AThemeReloadKeepsSelectItsSelectionAndItsNextPress( )
    {
        var s = WithRectangle( )
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var id = Assert.Single( s.App.State.Selection );
        ReloadTheme( s );

        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.Equal( [id], s.App.State.Selection );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s
            .Press( 600, 400 )
            .Release( );

        Assert.Empty( s.App.State.Selection );
        s
            .Press( 350, 250 )
            .Release( );

        Assert.Equal( [id], s.App.State.Selection );
        Assert.Single( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AThemeReloadKeepsCalloutAndItsNextPressPlacesACallout( bool selected )
    {
        var s = WithRectangle( )
            .Command( CommandNames.TogglePresenterMode );

        if ( selected )
        {
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );

            Assert.Single( s.App.State.Selection );
        }

        s.Command( CommandNames.EnterCalloutMode );

        Assert.Empty( s.App.State.Selection );
        ReloadTheme( s );

        Assert.Equal( Tool.Callout, s.Session.Tools.CurrentTool );
        Assert.Empty( s.App.State.Selection );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s
            .Press( 600, 400 )
            .Release( );

        Assert.IsType<CalloutShape>( s.Scene.Shapes[1] );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AChangedBehaviorAppliesUnlessSelectWasChosenAndReentryStartsAfresh( bool chosen )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode );

        if ( chosen )
        {
            s.Command( CommandNames.EnterSelectMode );
        }

        SetBehavior( s, PresenterToolBehavior.Laser );

        Assert.Equal( chosen ? PresentationMode.None : PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( chosen ? Tool.Select : Tool.Pen, s.Session.Tools.CurrentTool );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.TogglePresenterMode );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void AReloadThatLocksAHandChosenPointerCommitsTheOpenEditor( string command )
    {
        var s = HandChosenPointer( )
            .Command( command )
            .Press( 300, 250 )
            .Release( )
            .Text( "Unfinished" );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        var outcome = Lock( s );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Contains( outcome.Effects, effect => effect is EnableTextInput { CursorRect: null } );
        Assert.False( s.App.State.StickyNoteArmed );
        s.Key( TestKeys.Enter );
        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( "Unfinished", text.Text );
        Assert.Equal( command == CommandNames.EnterStickyNoteMode, text.TextStyle.Background is not null );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void AReloadThatLocksLeavesNoShapeForAnEmptyNewEditor( string command )
    {
        var s = HandChosenPointer( )
            .Command( command )
            .Press( 300, 250 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Lock( s );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.False( s.App.State.StickyNoteArmed );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void AThemeReloadWhileLockedCancelsTheLaserDragBeforeFurtherMotion( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } } )
            .Command( CommandNames.TogglePresenterMode )
            .Press( 300, 250 )
            .Move( 450, 350 );

        Assert.Equal( "canvas", s.App.Router.Captured?.Value );
        ReloadTheme( s );

        Assert.Null( s.App.Router.Captured );
        Assert.False( s.App.HasGesture );
        s
            .Move( 500, 400 )
            .Release( );

        Assert.Null( s.App.Router.Captured );
        var node = Assert.Single( s.App.Build( ), node => node.Key.Owner == "LaserInk" );
        var ink = Assert.IsType<PresentationVisual>( node.Payload );
        Assert.Equal( new Point2( 450, 350 ), Assert.Single( ink.Ink )[^1] );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void AReloadThatLocksDisarmsANoteWithoutOpeningAnEditor( )
    {
        var s = HandChosenPointer( )
            .Command( CommandNames.EnterStickyNoteMode );

        Assert.True( s.App.State.StickyNoteArmed );
        Lock( s );

        Assert.False( s.App.State.StickyNoteArmed );
        s
            .Press( 300, 250 )
            .Release( )
            .Text( "No editor" )
            .Key( TestKeys.Enter );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( CommandNames.EnterPenMode )]
    [InlineData( CommandNames.EnterRectangleMode )]
    [InlineData( CommandNames.EnterArrowMode )]
    [InlineData( CommandNames.ToggleShapePen )]
    public void AReloadThatLocksCancelsACapturedDrawingBeforeItsRelease( string command )
    {
        var s = HandChosenPointer( )
            .Command( command )
            .Press( 300, 250 )
            .Move( 450, 350 );

        Assert.True( s.App.HasGesture );
        Lock( s );

        Assert.False( s.App.HasGesture );
        s
            .Move( 500, 400 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void AReloadThatLocksCommitsEditsToExistingTextAndNotes( string command )
    {
        var s = HandChosenPointer( )
            .Command( command )
            .Press( 300, 250 )
            .Release( )
            .Text( "Original" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlA )
            .Text( "Unfinished replacement" );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        var original = Assert.Single( s.Scene.Shapes );
        Lock( s );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        var text = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( original.Id, text.Id );
        Assert.Equal( "Unfinished replacement", text.Text );
        Assert.Equal( 2, s.UndoCount );
    }

    [Theory]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    public void AThemeReloadWithAnUnchangedLockTreatsSelectedTextEditorsAsOutsidePresenterMode( string command )
    {
        var normal = SelectedTextEditor( command, presenting: false );
        var locked = SelectedTextEditor( command, presenting: true );

        Assert.Contains( TestSurfaceNames.Text, normal.Surfaces );
        Assert.Contains( TestSurfaceNames.Text, locked.Surfaces );
        var normalBefore = normal.Scene;
        var lockedBefore = locked.Scene;
        ReloadTheme( normal );
        ReloadTheme( locked );

        Assert.Contains( TestSurfaceNames.Text, normal.Surfaces );
        Assert.Equal( normal.Surfaces.Contains( TestSurfaceNames.Text ), locked.Surfaces.Contains( TestSurfaceNames.Text ) );
        Assert.Same( normalBefore, normal.Scene );
        Assert.Same( lockedBefore, locked.Scene );
        Assert.Equal( normal.UndoCount, locked.UndoCount );

        normal
            .Text( " after reload" )
            .Key( TestKeys.Enter );

        locked
            .Text( " after reload" )
            .Key( TestKeys.Enter );

        var normalText = Assert.IsType<TextShape>( Assert.Single( normal.Scene.Shapes ) );
        var lockedText = Assert.IsType<TextShape>( Assert.Single( locked.Scene.Shapes ) );
        Assert.Equal( "Unfinished replacement after reload", normalText.Text );
        Assert.Equal( normalText.Text, lockedText.Text );
        Assert.DoesNotContain( TestSurfaceNames.Text, normal.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Text, locked.Surfaces );
        Assert.Equal( 2, normal.UndoCount );
        Assert.Equal( normal.UndoCount, locked.UndoCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheLockDiscardsACropBeforeEnterOnEntryAndReload( bool reload )
    {
        var s = Scenario.Start( session: ImageEditingTests.ImageSession( ) );
        if ( reload )
        {
            s
                .Command( CommandNames.TogglePresenterMode )
                .Command( CommandNames.ToggleLaserPointer )
                .Command( CommandNames.ToggleLaserPointer );
        }
        else
        {
            SetBehavior( s, PresenterToolBehavior.LaserLocked );
        }

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "image-crop:nw" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 50, grip.Y + 25 )
            .Release( );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "image-crop:cut-away" );
        var before = s.Scene;
        if ( reload )
        {
            Lock( s );
        }
        else
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.DoesNotContain( "image-crop", s.Surfaces );
        s.Key( TestKeys.Enter );
        Assert.Same( before, s.Scene );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void AReloadThatLocksDuringAnEraserStrokeCancelsTheStrokeAndKeepsItsRestore( )
    {
        var config = new AppConfig
        {
            Keybindings = new AppConfig( ).Keybindings.SetItem( new( CommandIds.ToolHoldEraser ), ["F12"] )
        };

        var s = Scenario
            .Start( config )
            .Press( 300, 250 )
            .Move( 450, 350 )
            .Release( )
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.F12 )
            .Press( 350, 283 )
            .Move( 400, 317 );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        var before = s.Scene;
        Lock( s );
        Assert.False( s.App.HasGesture );

        s
            .Release( )
            .Key( TestKeys.F12, pressed: false );

        Assert.Same( before, s.Scene );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( 1, s.UndoCount );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheLockCancelsAStylePreviewSoALateCommitCannotPublishIt( bool reload )
    {
        var s = WithRectangle( );
        SetBehavior( s, reload ? PresenterToolBehavior.Keep : PresenterToolBehavior.LaserLocked );
        if ( reload )
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s.Scene;
        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );
        Assert.True( edit.Preview( "width", new PropertyValue.Number( 12 ) ) );
        if ( reload )
        {
            Lock( s );
        }
        else
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        Assert.False( edit.IsActive );
        edit.Commit( );
        Assert.Same( before, s.Scene );
        Assert.Null( s.App.State.Preview );
        Assert.Equal( 1, s.UndoCount );
    }

    private static Scenario SelectedTextEditor( string command, bool presenting )
    {
        var s = Scenario
            .Start( )
            .Command( command )
            .Press( 300, 250 )
            .Release( )
            .Text( "Original" )
            .Key( TestKeys.Enter );

        if ( presenting )
        {
            s.Command( CommandNames.TogglePresenterMode );
        }

        s.Command( CommandNames.EnterSelectMode );
        Lock( s );

        return s
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.EditSelectionText )
            .Key( TestKeys.CtrlA )
            .Text( "Unfinished replacement" );
    }

    private static Scenario HandChosenPointer( ) => Scenario
        .Start( )
        .Command( CommandNames.TogglePresenterMode )
        .Command( CommandNames.ToggleLaserPointer )
        .Command( CommandNames.ToggleLaserPointer );

    private static Scenario WithRectangle( ) => Scenario
        .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser } } )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 300, 200 )
        .Move( 400, 300 )
        .Release( );

    private static void ReloadTheme( Scenario s ) => s.App.ApplyConfiguration( s.App.State.Config with { Ui = new( ) { Theme = UiTheme.Light } } );

    private static Outcome Lock( Scenario s ) => SetBehavior( s, PresenterToolBehavior.LaserLocked );

    private static Outcome SetBehavior( Scenario s, PresenterToolBehavior behavior ) => s.App.ApplyConfiguration( s.App.State.Config with
    {
        Overlay = s.App.State.Config.Overlay with { PresenterToolBehavior = behavior }
    } );
}
