using Avalonia.Input;

namespace SharpMarker.Desktop.Tests;

internal sealed class ShortcutBindingHost : IDisposable
{
    private readonly PreviewTemporaryDirectory _directory = new( );

    internal ShortcutBindingHost( bool windowsReturn = false, bool twoWayF6 = false )
    {
        Displays.RequiresForegroundForReturn = windowsReturn;
        TwoWayF6 = twoWayF6;
        Path = _directory.File( "settings.json" );
        Session = new( new PreviewSessionServices { Time = Time } );
        Registrar = new( Queued );
        Panel = CreatePanel( );
        Panel.Show( );
    }

    internal static PreviewShortcut F6 => new( Key.F6, KeyModifiers.None );

    /// <summary>The default drawing toggle as the panel names it on the system running the test.</summary>
    internal static string DefaultLabel => OperatingSystem.IsMacOS( ) ? "Ctrl+Option+W" : "Ctrl+Shift+D";

    private bool TwoWayF6 { get; }

    internal string Path { get; }

    internal string DirectoryRoot => _directory.Root;

    internal ReadinessTestTime Time { get; } = new( );

    internal PreviewSession Session { get; }

    internal PreviewPanel Panel { get; }

    internal FakeDisplays Displays { get; } = new( );

    internal DeferredComposition Composition { get; } = new( );

    internal LifecycleSource Source { get; } = new( );

    internal Queue<Action> Queued { get; } = new( );

    internal FakeShortcutRegistrar Registrar { get; }

    internal PreviewPanel CreatePanel( ) => new( new PreviewPanelOptions( Windowed: false ) { SettingsPath = Path }, ( ) => { }, Session,
        new PreviewPanelServices
        {
            Lifecycle = Source,
            Displays = Displays,
            Composition = Composition,
            ShortcutRegister = Registrar.Register,
            TemporaryF6 = TwoWayF6 ? Registrar.RegisterTemporaryF6 : null,
            Time = Time
        } );

    internal async Task InitializeAsync( PreviewPanel? panel = null )
    {
        panel ??= Panel;
        if ( OperatingSystem.IsWindows( ) )
        {
            await panel.InitializeWindowsProfileAsync( );
        }

        await panel.Shortcuts.InitializeShortcutAsync( );
    }

    internal async Task ConfigureAsync( )
    {
        Panel.Show( );
        await InitializeAsync( );
        foreach ( var (action, gesture) in ShortcutBindingTests.OptionalBindings )
        {
            Assert.True( await Panel.Shortcuts.ApplyShortcutAsync( action, gesture ) );
        }
    }

    internal void Deliver( PreviewShortcut gesture, bool pressed )
    {
        Registrar.Active[gesture].Delivery.Post( pressed );
        Flush( );
    }

    internal void Flush( )
    {
        while ( Queued.TryDequeue( out var callback ) )
        {
            callback( );
        }
    }

    internal void Complete( )
    {
        EditingTestHost.Pump( );
        while ( Composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }
    }

    public void Dispose( )
    {
        Panel.Dispose( );
        Panel.Close( );
        _directory.Dispose( );
    }
}

internal sealed class FakeShortcutRegistrar( Queue<Action> queued )
{
    internal Dictionary<PreviewShortcut, Registration> Active { get; } = [];

    internal HashSet<PreviewShortcut> Unavailable { get; } = [];

    internal int Attempts { get; private set; }

    internal Action<PreviewShortcut>? Registering { get; set; }

    internal IPreviewShortcutRegistration? RegisterTemporaryF6( Action pressed, out int status ) =>
        Register( ShortcutBindingHost.F6, pressed, out status, released: null );

    internal IPreviewShortcutRegistration? Register( PreviewShortcut gesture, Action pressed, out int status, Action? released )
    {
        Attempts++;
        Registering?.Invoke( gesture );
        if ( Unavailable.Contains( gesture ) || Active.ContainsKey( gesture ) )
        {
            status = ConflictStatus;

            return null;
        }

        status = 0;
        var registration = new Registration( new( pressed, queued.Enqueue, released ), ( ) => Active.Remove( gesture ) );
        Active.Add( gesture, registration );

        return registration;
    }

    private const int ConflictStatus = -9878;

    internal sealed class Registration( PreviewShortcutDelivery delivery, Action remove ) : IPreviewShortcutRegistration
    {
        internal PreviewShortcutDelivery Delivery => delivery;

        internal bool HeldAtLifecycle { get; set; }

        public void ResetHeld( ) => delivery.Reset( );

        public void ResetForLifecycle( ) => delivery.ResetForLifecycle( HeldAtLifecycle );

        public void Dispose( )
        {
            delivery.Dispose( );
            remove( );
        }
    }
}
