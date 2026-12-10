using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Interaction;
using MouseButton = SharpMarker.Interaction.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutBindingTests
{
    [AvaloniaFact]
    public async Task OnlyToggleIsRegisteredByDefaultAndHoldingItTogglesOnceOnPress( )
    {
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        Assert.Equal( PreviewShortcut.Default, Assert.Single( host.Registrar.Active.Keys ) );
        host.Deliver( PreviewShortcut.Default, true );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        host.Time.Advance( ObservationMilliseconds );
        EditingTestHost.Pump( );
        host.Deliver( PreviewShortcut.Default, true );
        host.Deliver( PreviewShortcut.Default, false );
        Assert.True( host.Panel.IsDrawing );
        Assert.NotEqual( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        host.Deliver( PreviewShortcut.Default, true );
        Assert.False( host.Panel.IsInkVisible );
    }

    [AvaloniaFact]
    public async Task SeparateBindingsPersistReloadAndClearWithoutChangingToggle( )
    {
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        foreach ( var (action, gesture) in OptionalBindings )
        {
            Assert.Null( host.Panel.Shortcuts.ShortcutFor( action ) );
            Assert.True( await host.Panel.Shortcuts.ApplyShortcutAsync( action, gesture ) );
        }

        Assert.Equal( 4, host.Registrar.Active.Count );
        Assert.Equal( PreviewShortcut.Default, host.Panel.Shortcuts.DrawingShortcut );
        host.Panel.Dispose( );
        using var reopened = host.CreatePanel( );
        await host.InitializeAsync( reopened );
        foreach ( var (action, gesture) in OptionalBindings )
        {
            Assert.Equal( gesture, reopened.Shortcuts.ShortcutFor( action ) );
        }

        Assert.True( await reopened.Shortcuts.ApplyShortcutAsync( PreviewShortcutAction.Hold, null ) );
        Assert.Null( PreviewFileIO.LoadShortcuts( host.Path ).HoldShortcut );
        Assert.DoesNotContain( Hold, host.Registrar.Active.Keys );
        Assert.Equal( Stroke, reopened.Shortcuts.ShortcutFor( PreviewShortcutAction.Stroke ) );
        Assert.Equal( PreviewShortcut.Default, reopened.Shortcuts.DrawingShortcut );
    }

    [AvaloniaFact]
    public async Task ReturnToDrawNamesOnlyRegisteredGlobalShortcuts( )
    {
        using var host = new ShortcutBindingHost( );
        host.Registrar.Unavailable.Add( PreviewShortcut.Default );
        await host.InitializeAsync( );

        Assert.DoesNotContain( ShortcutBindingHost.DefaultLabel, host.Panel.ReturnToDrawInstruction );
        Assert.StartsWith( "Choose Draw", host.Panel.ReturnToDrawInstruction );

        using var configured = new ShortcutBindingHost( );
        configured.Registrar.Unavailable.Add( PreviewShortcut.Default );
        PreviewFileIO.SaveShortcuts( configured.Path, PreviewSettings.Default.With( PreviewShortcutAction.Passthrough, Passthrough ) );
        await configured.InitializeAsync( );
        Assert.Contains( "Ctrl+P", configured.Panel.ReturnToDrawInstruction );
    }

    [AvaloniaTheory]
    [InlineData( "Toggle" )]
    [InlineData( "Hold" )]
    [InlineData( "Stroke" )]
    [InlineData( "Passthrough" )]
    public async Task ConflictsKeepEveryPreviousBindingAndSavedBytes( string name )
    {
        var action = Enum.Parse<PreviewShortcutAction>( name );
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        var original = new PreviewShortcut( Key.J, KeyModifiers.Control );
        Assert.True( await host.Panel.Shortcuts.ApplyShortcutAsync( action, original ) );
        var saved = File.ReadAllBytes( host.Path );
        var registration = host.Registrar.Active[original];
        var taken = new PreviewShortcut( Key.K, KeyModifiers.Meta );
        host.Registrar.Unavailable.Add( taken );
        Assert.False( await host.Panel.Shortcuts.ApplyShortcutAsync( action, taken ) );
        var other = action == PreviewShortcutAction.Hold ? PreviewShortcutAction.Stroke : PreviewShortcutAction.Hold;
        Assert.False( await host.Panel.Shortcuts.ApplyShortcutAsync( other, original ) );
        Assert.Equal( original, host.Panel.Shortcuts.ShortcutFor( action ) );
        Assert.Same( registration, host.Registrar.Active[original] );
        Assert.Equal( saved, File.ReadAllBytes( host.Path ) );
        Assert.Contains( "unchanged", host.Panel.ShortcutStatus );
    }

    [AvaloniaTheory]
    [InlineData( "Toggle" )]
    [InlineData( "Hold" )]
    [InlineData( "Stroke" )]
    [InlineData( "Passthrough" )]
    public async Task PublicationFailureDisposesCandidateAndKeepsOldRegistration( string name )
    {
        var action = Enum.Parse<PreviewShortcutAction>( name );
        using var host = new ShortcutBindingHost( );
        await host.InitializeAsync( );
        var original = new PreviewShortcut( Key.J, KeyModifiers.Control );
        Assert.True( await host.Panel.Shortcuts.ApplyShortcutAsync( action, original ) );
        var registration = host.Registrar.Active[original];
        File.Delete( host.Path );
        Directory.CreateDirectory( host.Path );
        Assert.False( await host.Panel.Shortcuts.ApplyShortcutAsync( action, Hold ) );
        Assert.Equal( original, host.Panel.Shortcuts.ShortcutFor( action ) );
        Assert.Same( registration, host.Registrar.Active[original] );
        Assert.DoesNotContain( Hold, host.Registrar.Active.Keys );
        Assert.Empty( Directory.GetFiles( host.DirectoryRoot, $"{Path.GetFileName( host.Path )}{StorageNames.Tmp}*" ) );
    }

    [AvaloniaFact]
    public async Task HoldIsImmediateWhileStrokeAndPassthroughUseOnlyPressedEdges( )
    {
        using var host = new ShortcutBindingHost( );
        await host.ConfigureAsync( );
        host.Deliver( Hold, true );
        Assert.Equal( DrawRequest.Held, host.Session.Controller.State.Drawing.Requested );
        host.Complete( );
        host.Deliver( Hold, false );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
        host.Deliver( Stroke, true );
        host.Complete( );
        host.Deliver( Stroke, true );
        host.Deliver( Stroke, false );
        Assert.Equal( DrawRequest.OneStroke, host.Session.Controller.State.Drawing.Requested );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
        host.Session.Handle( new PointerButton( host.Session.Now, new( 400, 400 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
        host.Deliver( Passthrough, true );
        host.Complete( );
        Assert.False( host.Session.Controller.Passthrough );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( Passthrough, true );
        host.Deliver( Passthrough, false );
        Assert.False( host.Session.Controller.Passthrough );
        host.Deliver( Passthrough, true );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaTheory]
    [InlineData( "Stroke" )]
    [InlineData( "Passthrough" )]
    public async Task OptionalPressedActionCanRevealHiddenInkThroughReadiness( string name )
    {
        var action = Enum.Parse<PreviewShortcutAction>( name );
        using var host = new ShortcutBindingHost( );
        await host.ConfigureAsync( );
        var gesture = host.Panel.Shortcuts.ShortcutFor( action )!.Value;
        host.Deliver( gesture, true );
        Assert.True( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        host.Complete( );
        if ( action == PreviewShortcutAction.Stroke )
        {
            Assert.Equal( DrawRequest.OneStroke, host.Session.Controller.State.Drawing.Requested );
            Assert.True( host.Displays.HasInput );
        }
        else
        {
            Assert.True( host.Session.Controller.PassingThrough );
            Assert.False( host.Displays.HasInput );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SleepResetsAllBindingsWithoutRegistrationAndLateEdgesCannotResume( bool held )
    {
        using var host = new ShortcutBindingHost( );
        await host.ConfigureAsync( );
        host.Deliver( Hold, true );
        host.Complete( );
        var registrations = host.Registrar.Attempts;
        var deliveries = host.Registrar.Active.Values.ToArray( );
        foreach ( var delivery in deliveries )
        {
            delivery.Delivery.Post( true );
            delivery.Delivery.Post( false );
            delivery.HeldAtLifecycle = held;
        }

        host.Source.Send( PreviewLifecycleSignal.MachineSleep );
        host.Source.Send( PreviewLifecycleSignal.MachineWake );
        EditingTestHost.Pump( );
        host.Flush( );
        Assert.False( host.Panel.IsInkVisible );
        Assert.Equal( DrawRequest.Off, host.Session.Controller.State.Drawing.Requested );
        Assert.Equal( registrations, host.Registrar.Attempts );
        if ( held )
        {
            foreach ( var gesture in host.Registrar.Active.Keys )
            {
                host.Deliver( gesture, true );
                Assert.False( host.Panel.IsInkVisible );
                host.Deliver( gesture, false );
            }
        }

        host.Deliver( Hold, true );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        host.Deliver( Hold, false );
        Assert.False( host.Displays.HasInput );
    }

    internal static readonly PreviewShortcut Hold = new( Key.H, KeyModifiers.Control );

    internal static readonly PreviewShortcut Stroke = new( Key.S, KeyModifiers.Control );

    internal static readonly PreviewShortcut Passthrough = new( Key.P, KeyModifiers.Control );

    internal static readonly (PreviewShortcutAction Action, PreviewShortcut Gesture)[] OptionalBindings =
    [
        (PreviewShortcutAction.Hold, Hold), (PreviewShortcutAction.Stroke, Stroke), (PreviewShortcutAction.Passthrough, Passthrough)
    ];

    private const int ObservationMilliseconds = 2000;
}
