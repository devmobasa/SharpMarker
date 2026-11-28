using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchPressPolicyTests
{
    [Theory]
    [MemberData( nameof( TouchPressToolTable.Cases ), MemberType = typeof( TouchPressToolTable ) )]
    public void EveryToolHasAnExplicitPressPolicyWithoutChangingState( Tool tool, bool provisional )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = tool } };
        var s = Scenario.StartCanvas( session: session );

        AssertPolicyWithoutChanges( s, provisional ? TouchPressPolicy.Provisional : TouchPressPolicy.Deferred );
    }

    [Fact]
    public void TheToolTableCoversEveryTool( ) => Assert.Equal( Enum.GetValues<Tool>( ), TouchPressToolTable.Cases.Select( row => row.Data.Item1 ) );

    [Theory]
    [InlineData( DragTool.Rectangle, Modifiers.Shift, true )]
    [InlineData( DragTool.Callout, Modifiers.Shift, false )]
    [InlineData( DragTool.Select, Modifiers.Ctrl, false )]
    [InlineData( DragTool.Rectangle, Modifiers.Alt | Modifiers.Shift, false )]
    public void MappingsAndAltClassifyByTheResolvedTool( DragTool mapped, Modifiers mods, bool provisional )
    {
        var config = new AppConfig { Drawing = new( ) { ShiftDragTool = mapped, CtrlDragTool = mapped } };
        var s = Scenario.StartCanvas( config );

        AssertPolicyWithoutChanges( s, provisional ? TouchPressPolicy.Provisional : TouchPressPolicy.Deferred, mods );
    }

    [Fact]
    public void AQuickSelectionDefersEvenADrawingPress( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        s
            .Press( 220, 313, Modifiers.Alt )
            .Release( Modifiers.Alt );
        Assert.NotEmpty( s.App.State.Selection );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Fact]
    public void SpaceOnAMovableBoardDefersUnderThePresenterLockToo( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario
            .StartCanvas( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
        s.Command( CommandNames.TogglePresenterMode );
        Assert.True( s.App.State.PresenterToolLocked );
        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Fact]
    public void PresenterLaserLockOnlyPointsDespiteAnImmediateToolAndQuickSelection( )
    {
        var config = new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };
        var s = Scenario
            .StartCanvas( config )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        s
            .Press( 220, 313, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Command( CommandNames.EnterCalloutMode );

        s.Command( CommandNames.TogglePresenterMode );
        s.App.State.Selection = [s.Scene.Shapes[0].Id];

        Assert.True( s.App.State.PresenterToolLocked );
        AssertPolicyWithoutChanges( s, TouchPressPolicy.Provisional );
    }

    [Fact]
    public void CroppingDefersACanvasPressOutsideTheCrop( )
    {
        var s = Scenario.StartCanvas( session: ImageEditingTests.ImageSession( ) );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.CropImage );

        Assert.Contains( "image-crop", s.Surfaces );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Fact]
    public void DesktopRedactionRefusalIsDeferredWithoutTellingTheNotice( )
    {
        var config = new AppConfig { Capture = new( ) { Enabled = false } };
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario.StartCanvas( config, session );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Fact]
    public void AFreeformPolygonAndItsUnfinishedDraftAreDeferred( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterFreeformPolygonMode );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
        s
            .Press( 200, 300 )
            .Release( );

        Assert.True( Canvas( s ).HasFreeformDraft );
        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Fact]
    public void ARunningGestureDefersAnotherPress( )
    {
        var s = Scenario
            .StartCanvas( )
            .Press( 200, 300 )
            .Move( 205, 305 );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFullPageDefersDrawingButStillAllowsOnlyPointing( bool laser )
    {
        var config = new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } };
        var s = Scenario
            .StartCanvas( config )
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        if ( laser )
        {
            s.Command( CommandNames.ToggleLaserPointer );
        }

        AssertPolicyWithoutChanges( s, laser ? TouchPressPolicy.Provisional : TouchPressPolicy.Deferred );
    }

    [Fact]
    public void AnotherOwnersPreviewDefersDrawingThatWouldReplaceIt( )
    {
        var s = Scenario.StartCanvas( );
        var holder = new object( );
        var preview = new ScenePreview( s.Scene, shape => shape );
        s.App.State.PreviewSlot.Take( holder, preview );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
        Assert.Same( preview, s.App.State.Overlay );
    }

    [Fact]
    public void StickyNotesAreDeferred( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterStickyNoteMode );

        AssertPolicyWithoutChanges( s, TouchPressPolicy.Deferred );
    }

    internal static CanvasSurface Canvas( Scenario s ) => Assert.IsType<CanvasSurface>( s.App.State.Surfaces.Find<CanvasSurface>( ) );

    private static void AssertPolicyWithoutChanges( Scenario s, TouchPressPolicy expected, Modifiers mods = Modifiers.None )
    {
        var canvas = Canvas( s );
        var display = s.DisplayText( );
        var session = s.Session;
        var selection = s.App.State.Selection;
        var primary = s.App.State.Primary;
        var notice = s.App.State.Notices.Text;
        var owner = s.App.Router.PointerOwner;
        var capture = s.App.Router.Captured;
        var buttons = s.App.Router.ButtonsHeld;
        var version = s.App.State.Surfaces.Version;
        var pressTool = canvas.PressTool;
        var draft = canvas.HasFreeformDraft;
        var mode = canvas.Presentation.Mode;
        var drawing = canvas.Presentation.Drawing;

        Assert.Equal( expected, canvas.ClassifyTouchPress( new( 600, 450 ), mods ) );
        Assert.Equal( expected, s.App.ClassifyTouchPress( new( 600, 450 ), mods ) );
        Assert.Same( session, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( primary, s.App.State.Primary );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( owner, s.App.Router.PointerOwner );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( buttons, s.App.Router.ButtonsHeld );
        Assert.Equal( version, s.App.State.Surfaces.Version );
        Assert.Equal( pressTool, canvas.PressTool );
        Assert.Equal( draft, canvas.HasFreeformDraft );
        Assert.Equal( mode, canvas.Presentation.Mode );
        Assert.Equal( drawing, canvas.Presentation.Drawing );
        Assert.Equal( display, s.DisplayText( ) );
    }
}
