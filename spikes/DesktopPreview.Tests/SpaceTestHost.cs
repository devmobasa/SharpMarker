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

/// <summary>
/// An overlay panel showing the drawing, with workspace notifications a test publishes and fake displays, for macOS Space and focus
/// transitions.
/// </summary>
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
