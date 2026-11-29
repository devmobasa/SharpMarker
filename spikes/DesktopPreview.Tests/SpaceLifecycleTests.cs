using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using MouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SpaceLifecycleTests
{
    [AvaloniaTheory]
    [InlineData( "Draw", false )]
    [InlineData( "Draw", true )]
    [InlineData( "Hidden", false )]
    [InlineData( "Hidden", true )]
    [InlineData( "Pass through", false )]
    [InlineData( "Pass through", true )]
    public void SpaceAndFocusOrderingPreservesModeInkAndNativeInputWithoutActivation( string mode, bool focusFirst )
    {
        using var host = new SpaceTestHost( );
        host.Session.AddTestScene( );
        host.SetMode( mode );
        var before = host.Session.Snapshot;
        var visible = host.Panel.IsInkVisible;
        var drawing = host.Panel.IsDrawing;
        var passes = host.Session.Controller.PassingThrough;
        var inputChanges = host.Displays.InputChanges;

        host.ChangeSpaceWithFocusLoss( focusFirst );
        Assert.Equal( visible, host.Panel.IsInkVisible );
        Assert.Equal( drawing, host.Panel.IsDrawing );
        Assert.Equal( drawing, host.Displays.HasInput );
        Assert.Equal( inputChanges, host.Displays.InputChanges );
        Assert.Equal( passes, host.Session.Controller.PassingThrough );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        Assert.Equal( 0, host.Activations );
        Assert.Equal( 0, host.ModeChanges );
        Assert.False( host.Panel.IsVisible );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void SpaceKeepsTypedDraftOnTransparentAndBoardScenesAndRejectsOldIme( bool board, bool focusFirst )
    {
        using var host = new SpaceTestHost( );
        if ( board )
        {
            host.Session.Execute( CommandNames.ToggleWhiteboard );
        }

        LifecycleTests.BeginText( host.Session );

        var query = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        host.Canvas.RaiseEvent( query );
        var client = query.Client;
        Assert.NotNull( client );
        var before = host.Session.Snapshot;
        var inputChanges = host.Displays.InputChanges;

        host.ChangeSpaceWithFocusLoss( focusFirst );
        client.SetPreeditText( "stale" );
        Assert.Equal( "typed", host.Session.Controller.Router.TextInput!.Text );
        Assert.DoesNotContain( host.Session.Controller.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        Assert.True( host.Panel.IsDrawing );
        Assert.True( host.Displays.HasInput );
        Assert.Equal( inputChanges, host.Displays.InputChanges );
        Assert.Equal( 0, host.Activations );
        Assert.Equal( 0, host.ModeChanges );
        Assert.False( host.Panel.IsVisible );

        host.Canvas.Focus( );
        host.Window.KeyTextInput( " after" );
        host.Session.Handle( new SharpMarker.Interaction.Input.KeyEvent( host.Session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
        Assert.Equal( "typed after", Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );
        Assert.Equal( before.Histories[before.Document.ActiveScene].Undo.Length + 1,
            host.Session.Snapshot.Histories[before.Document.ActiveScene].Undo.Length );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SpaceCancelsCapturedGestureAndNextContactStartsIndependently( bool focusFirst )
    {
        using var host = new SpaceTestHost( );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        var before = host.Session.Snapshot;
        host.Window.MouseDown( new( 400, 350 ), MouseButton.Left );
        host.Window.MouseMove( new( 500, 450 ) );
        Assert.NotNull( host.Session.Controller.Router.Captured );

        host.ChangeSpaceWithFocusLoss( focusFirst );
        host.Window.MouseUp( new( 500, 450 ), MouseButton.Left );
        Assert.Null( host.Session.Controller.Router.Captured );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 0, host.Activations );

        host.Window.MouseDown( new( 600, 350 ), MouseButton.Left );
        host.Window.MouseMove( new( 700, 450 ) );
        host.Window.MouseUp( new( 700, 450 ), MouseButton.Left );
        var rectangle = Assert.IsType<RectangleShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( new Point2( 600, 350 ), rectangle.Placement.Origin );
        Assert.Equal( new Size2( 100, 100 ), rectangle.Size );
        Assert.Equal( before.Histories[before.Document.ActiveScene].Undo.Length + 1,
            host.Session.Snapshot.Histories[before.Document.ActiveScene].Undo.Length );
    }

    [AvaloniaTheory]
    [InlineData( "MachineSleep", false )]
    [InlineData( "MachineSleep", true )]
    [InlineData( SelectedDisplayLoss, false )]
    [InlineData( SelectedDisplayLoss, true )]
    public void HiddenWinsWhenSpaceOverlapsSleepOrSelectedDisplayLoss( string interruption, bool spaceFirst )
    {
        using var host = new SpaceTestHost( );
        LifecycleTests.BeginText( host.Session );
        if ( spaceFirst )
        {
            host.ChangeSpaceWithFocusLoss( focusFirst: true );
        }

        Interrupt( host, interruption );
        EditingTestHost.Pump( );
        host.ChangeSpaceWithFocusLoss( focusFirst: false );
        host.Notifications.Publish!( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( "typed", Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) ).Text );
        Assert.Equal( 0, host.Activations );
    }

    [AvaloniaFact]
    public void SpaceUsesSharedFocusPolicyForHelpAndLateDeliveryAfterDisposalIsInert( )
    {
        using var host = new SpaceTestHost( );
        host.Session.Execute( CommandNames.ToggleHelp );
        Assert.Contains( host.Session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "help" );

        host.ChangeSpaceWithFocusLoss( focusFirst: true );
        Assert.DoesNotContain( host.Session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "help" );
        Assert.True( host.Panel.IsDrawing );

        host.Notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
        host.Panel.Dispose( );
        host.Notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
        EditingTestHost.Pump( );
        Assert.Equal( 1, host.Notifications.Removals );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( 0, host.Activations );
    }

    private static void Interrupt( SpaceTestHost host, string interruption )
    {
        if ( interruption == SelectedDisplayLoss )
        {
            host.LoseSelectedDisplay( );
        }
        else
        {
            host.Notifications.Publish!( Enum.Parse<PreviewLifecycleSignal>( interruption ) );
        }
    }

    private const string SelectedDisplayLoss = "SelectedDisplayLoss";
}

internal sealed class SpaceTestHost : IDisposable
{
    private readonly PreviewTemporaryDirectory _directory = new( );

    internal SpaceTestHost( )
    {
        // Drawing readiness runs on a clock only a test moves, so a slow first frame cannot expire the showing and leave the canvas unfocused.
        var source = new MacWorkspaceLifecycleSource( Notifications );
        Panel = new( false, ( ) => { }, Session, settingsPath: _directory.File( "settings.json" ),
            lifecycleSource: source, displays: Displays, composition: new ImmediateComposition( ), readinessTime: new ReadinessTestTime( ) );

        Panel.EnableMenuBar( );
        Panel.Show( );
        Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Window = Displays.Window!;
        Canvas = Assert.IsType<PreviewCanvas>( Window.Content );
        Window.Activated += ( _, _ ) => Activations++;
        Panel.Activated += ( _, _ ) => Activations++;
    }

    internal PreviewSession Session { get; } = new( );

    internal PreviewPanel Panel { get; }

    internal FakeWorkspaceNotifications Notifications { get; } = new( );

    internal FakeDisplays Displays { get; } = new( );

    internal Window Window { get; }

    internal PreviewCanvas Canvas { get; }

    internal int Activations { get; private set; }

    internal int ModeChanges { get; private set; }

    internal void SetMode( string mode )
    {
        if ( mode == "Hidden" )
        {
            Panel.HideOverlay( );
        }
        else if ( mode == "Pass through" )
        {
            Panel.PassThrough( );
        }

        EditingTestHost.Pump( );
    }

    internal void ChangeSpaceWithFocusLoss( bool focusFirst )
    {
        Panel.StateChanged -= CountModeChange;
        Panel.StateChanged += CountModeChange;
        if ( focusFirst )
        {
            Window.PlatformImpl!.Deactivated!( );
        }

        Notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
        Notifications.Publish!( PreviewLifecycleSignal.SpaceChanged );
        EditingTestHost.Pump( );
        if ( !focusFirst )
        {
            Window.PlatformImpl!.Deactivated!( );
        }

        EditingTestHost.Pump( );
    }

    /// <summary>The selected display goes away; the panel finds out as AppKit tells it, through a display refresh.</summary>
    internal void LoseSelectedDisplay( )
    {
        Displays.Items = [DisplayTestHost.External];
        Panel.RefreshDisplays( );
    }

    public void Dispose( )
    {
        Panel.Dispose( );
        Panel.Close( );
        _directory.Dispose( );
    }

    private void CountModeChange( ) => ModeChanges++;
}
