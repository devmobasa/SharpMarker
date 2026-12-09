using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Passthrough's drawing takes input back without leaving passthrough: the overlay owns input while drawing is sticky, while a held request
/// has the keyboard, while a canvas gesture is under way and while a drawing surface is open; otherwise input passes through.
/// </summary>
public sealed class PassthroughDrawingTests
{
    [Fact]
    public void TheChipsDrawTakesInputUntilPassThrough( )
    {
        var s = Passing( );

        PassthroughTests.Click( s, "draw" );

        Assert.True( s.App.Passthrough );
        Assert.False( s.App.PassingThrough );
        Assert.Null( s.App.InputArea );
        Assert.True( s.App.DrawingKeyboard );
        Assert.Equal( "Drawing", Label( s ) );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );

        PassthroughTests.Click( s, "draw" );

        Assert.True( s.App.PassingThrough );
        Assert.NotNull( s.App.InputArea );
        Assert.False( s.App.DrawingKeyboard );
        Assert.Equal( "Clicks reach the desktop", Label( s ) );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void TheDrawToggleEntersPassthroughWithDrawingAndTheCloseLeavesBoth( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle );

        Assert.True( s.App.Passthrough );
        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );

        PassthroughTests.Click( s, "close" );

        Assert.False( s.App.Passthrough );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.ToolbarPen );
    }

    [Fact]
    public void TheHeldDrawToggleClosesReplayAndLetsTheFirstStrokeDraw( )
    {
        var s = Supported( );

        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( )
            .Command( CommandNames.ReplayDrawing );

        Assert.NotNull( s.App.State.Replay );

        s.Command( CommandNames.PassthroughDrawToggle, s.App.State.Clock.After( TimeSpan.FromSeconds( 1 ) ) );

        Assert.Null( s.App.State.Replay );
        Assert.Equal( DrawRequest.Held, s.App.State.Drawing.Requested );

        Focus( s, true );

        s
            .Press( 300, 300 )
            .Move( 360, 340 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( 999, DrawRequest.Held, 0 )]
    [InlineData( 1000, DrawRequest.Off, 1 )]
    public void KeyboardEnterAppliesTheHoldDeadlineBeforeTheNextKey( int focusMilliseconds, DrawRequest drawing, int remainingShapes )
    {
        var s = Supported( );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        var deadline = s.App.State.Clock.After( TimeSpan.FromSeconds( 1 ) );
        s.Command( CommandNames.PassthroughDrawToggle, deadline );
        Assert.True( s.App.AcquiringInput );

        s.Wait( focusMilliseconds );
        Focus( s, true );
        s.Key( TestKeys.CtrlZ );

        Assert.Equal( drawing, s.App.State.Drawing.Requested );
        Assert.Equal( remainingShapes, s.Scene.Shapes.Length );
    }

    [Fact]
    public void AHeldRequestAcquiresTheKeyboardBeforeItTakesThePointer( )
    {
        var s = Supported( );

        var (_, generation) = s.App.HoldDrawing( );

        Assert.NotNull( generation );
        Assert.True( s.App.Passthrough );
        Assert.True( s.App.AcquiringInput );
        Assert.True( s.App.DrawingKeyboard );
        Assert.NotNull( s.App.InputArea );
        Assert.Equal( "Drawing · held", Label( s ) );

        Focus( s, true );

        Assert.False( s.App.AcquiringInput );
        Assert.Null( s.App.InputArea );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );

        s.App.ReleaseDrawing( generation!.Value );

        Assert.True( s.App.PassingThrough );
        Assert.False( s.App.DrawingKeyboard );
    }

    [Fact]
    public void AReleaseEndsOnlyItsOwnHeldRequest( )
    {
        var s = Supported( );
        var (_, older) = s.App.HoldDrawing( );
        var (_, newer) = s.App.HoldDrawing( );

        s.App.ReleaseDrawing( older!.Value );
        Assert.Equal( DrawRequest.Held, s.App.State.Drawing.Requested );

        s
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.PassthroughDrawToggle );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        s.App.ReleaseDrawing( newer!.Value );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
    }

    [Fact]
    public void AShortReleaseKeepsOnlyTheCurrentHeldRequestAndPreservesInput( )
    {
        var s = Supported( );
        var (_, older) = s.App.HoldDrawing( );
        var (_, current) = s.App.HoldDrawing( );
        Focus( s, true );

        s.App.KeepDrawing( older!.Value );
        Assert.Equal( DrawRequest.Held, s.App.State.Drawing.Requested );
        s.App.KeepDrawing( current!.Value );
        Focus( s, false );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        Assert.False( s.App.PassingThrough );
    }

    [Fact]
    public void AShortReleaseCannotRestoreAStoppedHeldRequest( )
    {
        var s = Supported( );
        var (_, generation) = s.App.HoldDrawing( );
        Focus( s, true );
        Focus( s, false );

        s.App.KeepDrawing( generation!.Value );

        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        Assert.True( s.App.PassingThrough );
    }

    [Fact]
    public void LosingTheKeyboardEndsAHoldThatHadItButNotStickyDrawing( )
    {
        var held = Supported( );
        held.App.HoldDrawing( );
        Focus( held, true );

        Focus( held, false );

        Assert.Equal( DrawRequest.Off, held.App.State.Drawing.Requested );
        Assert.True( held.App.PassingThrough );

        var sticky = Supported( )
            .Command( CommandNames.PassthroughDrawToggle );

        Focus( sticky, true );
        Focus( sticky, false );
        Assert.Equal( DrawRequest.Sticky, sticky.App.State.Drawing.Requested );
    }

    [Fact]
    public void StoppingDuringAStrokeKeepsInputUntilTheStrokeEndsAndCommitsItOnce( )
    {
        var s = Supported( );
        var (_, generation) = s.App.HoldDrawing( );
        Focus( s, true );
        s
            .Press( 200, 300 )
            .Move( 240, 320 );

        s.App.ReleaseDrawing( generation!.Value );

        Assert.False( s.App.PassingThrough );
        s
            .Move( 280, 360 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.True( s.App.PassingThrough );
        Assert.NotNull( s.App.InputArea );
    }

    [Fact]
    public void ThePaletteKeepsInputAfterDrawingStopsAndClosingItPassesInputThrough( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.OpenCommandPalette );

        Assert.True( s.App.Passthrough );

        s.App.Execute( CommandNames.PassthroughDrawToggle );

        Assert.False( s.App.PassingThrough );
        s.Key( TestKeys.Escape );
        Assert.True( s.App.Passthrough );
        Assert.True( s.App.PassingThrough );
    }

    [Fact]
    public void EscapeStopsDrawingAfterTheGestureAndKeysArePassedThroughAfterwards( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Press( 200, 300 )
            .Move( 240, 320 );

        s.Key( TestKeys.Escape );

        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        Assert.Empty( s.Scene.Shapes );
        s.Release( );

        s.Key( TestKeys.Escape );

        Assert.True( s.App.Passthrough );
        Assert.Equal( DrawRequest.Off, s.App.State.Drawing.Requested );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape );

        Assert.True( s.App.Passthrough );
    }

    [Fact]
    public void StoppingDrawingKeepsTypedTextAndEndsTextEntry( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "kept" );

        Assert.NotNull( s.App.Router.TextInput );

        PassthroughTests.Click( s, "draw" );

        Assert.Null( s.App.Router.TextInput );
        Assert.Contains( s.Scene.Shapes, shape => shape is TextShape { Text: "kept" } );
        Assert.True( s.App.PassingThrough );
    }

    [Theory]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.FocusToolbar )]
    public void LeavingPassthroughForChromeCommandsTurnsTextInputOff( string command )
    {
        var time = new ManualTimeProvider( );
        var runtime = new InteractionRuntime( new( ), time, new TestTextLayout( ), new( 800, 600 ) );
        runtime.Passthrough.Supported = true;

        runtime.Execute( CommandNames.PassthroughDrawToggle );
        runtime.Execute( CommandNames.EnterTextMode );
        runtime.Text.BeginText( new( 300, 300 ) );
        runtime.Handle( new TextCommit( time.GetTimestamp( ), "kept", 0, 0 ) );

        Assert.Equal( ChromeMode.Passthrough, runtime.State.ChromeMode );
        Assert.Equal( "kept", runtime.Router.TextInput?.Text );

        // The typing gate refuses these commands, so exercise the handler dispatch directly.
        var outcome = runtime.CanvasCommands.Run( runtime.Commands.Get( command ), null, Modifiers.None, null );

        Assert.NotEqual( ChromeMode.Passthrough, runtime.State.ChromeMode );
        Assert.Contains( outcome.Effects, effect => effect is EnableTextInput { CursorRect: null } );
    }

    [Fact]
    public void DrawingSurfacesStayButOtherModalsStillEndPassthrough( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.OpenCommandPalette );

        Assert.True( s.App.Passthrough );

        var picked = Supported( )
            .Command( CommandNames.PassthroughDrawToggle );

        picked.App.OpenColorPicker( );

        Assert.False( picked.App.Passthrough );
        Assert.Equal( DrawRequest.Off, picked.App.State.Drawing.Requested );
    }

    [Fact]
    public void KeysHeldWhenDrawingStopsAreNotLatchedWhenItStartsAgain( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Key( TestKeys.Space );

        PassthroughTests.Click( s, "draw" );
        PassthroughTests.Click( s, "draw" );
        s
            .Press( 200, 300 )
            .Move( 260, 340 )
            .Release( );

        // A latched Space would have panned instead of drawing.
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void ThePalettesShortcutEditorKeepsPassthroughWhileDrawing( )
    {
        var s = Supported( )
            .Command( CommandNames.PassthroughDrawToggle )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "undo" )
            .Key( TestKeys.CtrlE );

        Assert.Contains( s.App.State.Surfaces.Items, surface => surface.Id.Value == "shortcut-capture" );
        Assert.True( s.App.Passthrough );
        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
    }

    private static string Label( Scenario s ) =>
        (( WidgetVisual ) s
            .App.Build( )
            .Single( node => node.Key.Owner == "passthrough-chip:label" )
            .Payload).Label;

    private static void Focus( Scenario s, bool gained ) => s.Send( new FocusChanged( s.App.State.Clock.Timestamp, true, false, gained ) );

    private static Scenario Passing( ) => Supported( )
        .Command( CommandNames.TogglePassthrough );

    private static Scenario Supported( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;

        return s;
    }
}
