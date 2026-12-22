using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.TestSupport;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class LayoutKeyTests
{
    [AvaloniaTheory]
    [InlineData( RawInputModifiers.Alt, false )]
    [InlineData( RawInputModifiers.Meta, false )]
    [InlineData( RawInputModifiers.None, false )]
    [InlineData( RawInputModifiers.None, true )]
    public void ControlsReleaseTheirHoldAfterModifiersOrFocusLeave( RawInputModifiers remaining, bool deactivate )
    {
        using var host = new LifecycleTestHost( );
        var button = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( item => item.Content as string == "Draw" );
        Assert.True( button.Focus( ) );
        Assert.True( host.Panel.IsDrawing );
        Bind( host.Session, CommandIds.ToolHoldEraser, "Ctrl+Alt+L" );

        RawKey( host.Panel, Key.L, PhysicalKey.L, RawInputModifiers.Meta | RawInputModifiers.Alt, "@", "l", RawInputModifiers.Alt );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );

        if ( deactivate )
        {
            host.Panel.PlatformImpl!.Deactivated!( );
        }
        else
        {
            host.Panel.KeyRelease( Key.L, remaining, PhysicalKey.L, "@" );
        }

        Assert.Equal( Tool.Pen, host.Session.Snapshot.Tools.CurrentTool );
    }

    [AvaloniaFact]
    public void CanvasReleasesHeldQWhenCommandIsDown( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.ToolHoldEraser, "Q" );

        RawKey( host.Window, Key.Q, PhysicalKey.Q, RawInputModifiers.None, "q", "q", RawInputModifiers.None );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );

        host.Window.KeyRelease( Key.Q, RawInputModifiers.Meta, PhysicalKey.Q, "q" );

        Assert.Equal( Tool.Pen, host.Session.Snapshot.Tools.CurrentTool );
    }

    [AvaloniaFact]
    public void DeactivatingControlsBeforePeekOpensDoesNotOpenBoardsAndPages( )
    {
        using var host = new LifecycleTestHost( time: new ManualTimeProvider( ) );
        StartControlsPeek( host );

        DeactivateControlsAndReleasePeek( host );

        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Peek ) ) );
        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Boards ) ) );
    }

    [AvaloniaFact]
    public void DeactivatingControlsWithAPeekChoiceDoesNotSwitchBoards( )
    {
        using var host = new LifecycleTestHost( time: new ManualTimeProvider( ) );
        StartControlsPeek( host );
        var board = host.Session.Snapshot.Document.Active.Board;
        host.Session.Handle( new KeyEvent( host.Session.Now, KeyCode.ArrowRight, "", true, false, Modifiers.None ) );
        Assert.Contains( host.Session.Controller.Build( ), node => node.Key.Owner == "peek:strip" );

        DeactivateControlsAndReleasePeek( host );

        Assert.Equal( board, host.Session.Snapshot.Document.Active.Board );
        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Peek ) ) );
        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Boards ) ) );
    }

    private static void StartControlsPeek( LifecycleTestHost host )
    {
        var button = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( item => item.Content as string == "Draw" );
        Assert.True( button.Focus( ) );
        Bind( host.Session, CommandIds.ScenesPeekBoards, "Ctrl+L" );

        Assert.True( RawKey( host.Panel, Key.L, PhysicalKey.L, RawInputModifiers.Meta, "l", "l", RawInputModifiers.None ) );
        Assert.True( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Peek ) ) );
        Assert.DoesNotContain( host.Session.Controller.Build( ), node => node.Key.Owner == "peek:strip" );
    }

    private static void DeactivateControlsAndReleasePeek( LifecycleTestHost host )
    {
        host.Panel.PlatformImpl!.Deactivated!( );
        host.Panel.KeyRelease( Key.L, RawInputModifiers.None, PhysicalKey.L, "l" );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void ChangingThePeekChordCancelsBeforeOrAfterAChoice( bool chooseBoard )
    {
        using var host = new EditingTestHost( time: new ManualTimeProvider( ) );
        Assert.True( host.Canvas.Focus( ) );
        var board = host.Session.Snapshot.Document.Active.Board;

        Assert.True( RawKey( host.Window, Key.F3, PhysicalKey.F3, RawInputModifiers.None, null, null, RawInputModifiers.None ) );
        Assert.True( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Peek ) ) );
        Assert.DoesNotContain( host.Session.Controller.Build( ), node => node.Key.Owner == "peek:strip" );

        if ( chooseBoard )
        {
            host.Key( Key.Right );
            Assert.Contains( host.Session.Controller.Build( ), node => node.Key.Owner == "peek:strip" );
        }

        host.Window.KeyPress( Key.LeftShift, RawInputModifiers.Shift, PhysicalKey.ShiftLeft, null );
        Assert.True( RawKey( host.Window, Key.F3, PhysicalKey.F3, RawInputModifiers.Shift, null, null, RawInputModifiers.None ) );
        host.Window.KeyRelease( Key.F3, RawInputModifiers.Shift, PhysicalKey.F3, null );

        Assert.Equal( board, host.Session.Snapshot.Document.Active.Board );
        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Peek ) ) );
        Assert.False( host.Session.Controller.State.Surfaces.Contains( new( TestSurfaceNames.Boards ) ) );
    }

    [AvaloniaFact]
    public void FocusCancellationLetsAFormerDeadKeyStartAFreshShortcut( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, "E" );
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        RawKey( host.Window, Key.E, PhysicalKey.E, RawInputModifiers.Alt, "´", null, RawInputModifiers.Alt );
        Assert.Equal( width, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
        host.Canvas.CancelInput( );

        RawKey( host.Window, Key.E, PhysicalKey.E, RawInputModifiers.None, "e", "e", RawInputModifiers.None );

        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > width );
    }

    [AvaloniaFact]
    public void ALayoutSwitchStopsRepeatingUntilTheNextPress( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, "=" );
        Bind( host.Session, CommandIds.StyleDecreaseThickness, "]" );
        var before = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        RawKey( host.Window, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None );
        var pressed = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( pressed > before );

        RawKey( host.Window, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None );
        var repeated = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( repeated > pressed );

        RawKey( host.Window, Key.OemCloseBrackets, PhysicalKey.Equal, RawInputModifiers.None, "]", "]", RawInputModifiers.None );
        Assert.Equal( repeated, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
        RawKey( host.Window, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None );
        Assert.Equal( repeated, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
        host.Window.KeyRelease( Key.OemCloseBrackets, RawInputModifiers.None, PhysicalKey.Equal, "]" );

        RawKey( host.Window, Key.OemCloseBrackets, PhysicalKey.Equal, RawInputModifiers.None, "]", "]", RawInputModifiers.None );

        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width < repeated );
    }

    [AvaloniaFact]
    public void ControlsSuppressBareEqualsAfterCommandEquals( )
    {
        using var host = new LifecycleTestHost( );
        var button = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( item => item.Content as string == "Draw" );
        Assert.True( button.Focus( ) );
        Assert.True( host.Panel.IsDrawing );
        Bind( host.Session, CommandIds.StyleDecreaseThickness, "Ctrl+=" );
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.Meta, "=", "=", RawInputModifiers.None ) );
        var pressed = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( pressed < width );
        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.Meta, "=", "=", RawInputModifiers.None ) );
        var repeated = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( repeated < pressed );
        host.Panel.KeyRelease( Key.LWin, RawInputModifiers.None, PhysicalKey.MetaLeft, null );

        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None ) );
        Assert.Equal( repeated, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
        host.Panel.KeyRelease( Key.OemPlus, RawInputModifiers.None, PhysicalKey.Equal, "=" );

        Assert.False( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None ) );
        Assert.Equal( repeated, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SuppressedEqualsSurvivesFocusMovingBetweenControlsAndCanvas( bool deactivateApplication )
    {
        using var host = new LifecycleTestHost( );
        var canvas = Assert.IsType<PreviewCanvas>( host.Panel.FocusManager!.GetFocusedElement( ) );
        var overlay = Assert.IsType<Window>( TopLevel.GetTopLevel( canvas ) );
        var button = host.Panel
            .GetVisualDescendants( )
            .OfType<Button>( )
            .Single( item => item.Content as string == "Draw" );
        Assert.True( button.Focus( ) );
        Assert.True( host.Panel.IsDrawing );
        Bind( host.Session, CommandIds.StyleDecreaseThickness, "Ctrl+=" );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, "=" );
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.Meta, "=", "=", RawInputModifiers.None ) );
        var pressed = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( pressed < width );
        host.Panel.KeyRelease( Key.LWin, RawInputModifiers.None, PhysicalKey.MetaLeft, null );
        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None ) );
        Assert.Equal( pressed, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );

        host.Panel.PlatformImpl!.Deactivated!( );
        Assert.True( canvas.Focus( ) );
        Assert.True( RawKey( overlay, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None ) );
        Assert.Equal( pressed, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );

        Assert.True( button.Focus( ) );
        Assert.True( RawKey( host.Panel, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.Meta, "=", "=", RawInputModifiers.None ) );
        Assert.Equal( pressed, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );

        if ( deactivateApplication )
        {
            host.Source.Send( PreviewLifecycleSignal.ApplicationDeactivated );
            EditingTestHost.Pump( );
        }
        else
        {
            host.Panel.KeyRelease( Key.OemPlus, RawInputModifiers.None, PhysicalKey.Equal, "=" );
        }

        Assert.True( canvas.Focus( ) );
        Assert.True( RawKey( overlay, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", "=", RawInputModifiers.None ) );
        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > pressed );
    }

    [AvaloniaFact]
    public void AShiftedDigitRepeatCannotRunTheUnshiftedChordAfterALayoutSwitch( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, "Ctrl+Shift+3" );
        Bind( host.Session, CommandIds.StyleDecreaseThickness, "Ctrl+3" );
        var modifiers = RawInputModifiers.Control | RawInputModifiers.Shift;
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, Key.D3, PhysicalKey.Digit3, modifiers, "§", "§", RawInputModifiers.Shift, platform: KnownPlatformKeyInfoFormats.MacOS );
        var pressed = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
        Assert.True( pressed > width );

        // The new layout types 3 with Shift. The Shift stays in the chord, so the key repeats Ctrl+Shift+3 and never becomes Ctrl+3.
        RawKey( host.Window, Key.D3, PhysicalKey.Digit3, modifiers, "3", "3", RawInputModifiers.Shift, platform: KnownPlatformKeyInfoFormats.MacOS );
        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > pressed );
    }

    [AvaloniaFact]
    public void CommandQRepeatCancelsTheEraserAndSuppressesRepeats( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.ToolHoldEraser, "Q" );

        RawKey( host.Window, Key.Q, PhysicalKey.Q, RawInputModifiers.None, "q", "q", RawInputModifiers.None );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );

        RawKey( host.Window, Key.Q, PhysicalKey.Q, RawInputModifiers.Meta, "q", "q", RawInputModifiers.None );
        Assert.Equal( Tool.Pen, host.Session.Snapshot.Tools.CurrentTool );
        RawKey( host.Window, Key.Q, PhysicalKey.Q, RawInputModifiers.None, "q", "q", RawInputModifiers.None );
        Assert.Equal( Tool.Pen, host.Session.Snapshot.Tools.CurrentTool );
        host.Window.KeyRelease( Key.Q, RawInputModifiers.None, PhysicalKey.Q, "q" );

        RawKey( host.Window, Key.Q, PhysicalKey.Q, RawInputModifiers.None, "q", "q", RawInputModifiers.None );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );
    }

    [AvaloniaFact]
    public void OptionLeftDoesNotJumpToTheStartAfterCommandLeft( )
    {
        using var host = new EditingTestHost( );
        OpenText( host );
        const string firstLine = "first line";
        host.Window.KeyTextInput( firstLine );
        host.Key( Key.Return, RawInputModifiers.Shift );
        host.Window.KeyTextInput( "second line" );

        RawKey( host.Window, Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.Meta, null, null, RawInputModifiers.None );
        var startOfSecondLine = firstLine.Length + 1;
        Assert.Equal( startOfSecondLine, host.Session.Controller.Router.TextInput!.Caret );

        RawKey( host.Window, Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.Alt, null, null, RawInputModifiers.None );
        Assert.Equal( startOfSecondLine, host.Session.Controller.Router.TextInput!.Caret );
    }

    [AvaloniaFact]
    public void RepeatedBackspaceStopsDeletingAfterControlIsReleased( )
    {
        using var host = new EditingTestHost( );
        OpenText( host );
        host.Window.KeyTextInput( "one two three" );

        RawKey( host.Window, Key.Back, PhysicalKey.Backspace, RawInputModifiers.Control, null, null, RawInputModifiers.None );
        Assert.Equal( "one two ", host.Session.Controller.Router.TextInput!.Text );
        host.Window.KeyRelease( Key.LeftCtrl, RawInputModifiers.None, PhysicalKey.ControlLeft, null );

        RawKey( host.Window, Key.Back, PhysicalKey.Backspace, RawInputModifiers.None, null, null, RawInputModifiers.None );

        Assert.Equal( "one two ", host.Session.Controller.Router.TextInput!.Text );
    }

    [AvaloniaFact]
    public void RepeatedLeftStopsExtendingSelectionAfterShiftIsReleased( )
    {
        using var host = new EditingTestHost( );
        OpenText( host );
        host.Window.KeyTextInput( "text" );

        RawKey( host.Window, Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.Shift, null, null, RawInputModifiers.None );
        var selected = host.Session.Controller.Router.TextInput!;
        Assert.Equal( 3, selected.Caret );
        Assert.Equal( 4, selected.Anchor );
        host.Window.KeyRelease( Key.LeftShift, RawInputModifiers.None, PhysicalKey.ShiftLeft, null );

        RawKey( host.Window, Key.Left, PhysicalKey.ArrowLeft, RawInputModifiers.None, null, null, RawInputModifiers.None );

        var repeated = host.Session.Controller.Router.TextInput!;
        Assert.Equal( 3, repeated.Caret );
        Assert.Equal( 4, repeated.Anchor );
    }
}
