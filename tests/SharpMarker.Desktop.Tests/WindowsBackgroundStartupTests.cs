using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop.Tests;

public sealed class WindowsBackgroundStartupTests
{
    [AvaloniaFact]
    public async Task HiddenOwnerOpensSavedSessionAndHandlesDrawBeforeControlsOpen( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "The preview starts its Windows owner without showing controls." );
        using var temporary = new PreviewTemporaryDirectory( );
        using var previous = new PreviewSession( );
        previous.AddTestScene( );
        var defaultPath = AppPaths.ForProfile( temporary.Root ).DefaultSession;
        using ( var store = new SessionStore( defaultPath ) )
        {
            var saved = store.Save( previous.Snapshot, 0 );
            Assert.True( saved.Success );
            saved.Value!.Dispose( );
        }

        var callbacks = new Queue<Action>( );
        var registrar = new FakeShortcutRegistrar( callbacks );
        var composition = new DeferredComposition( );
        using var session = new PreviewSession( );
        var panelOptions = new PreviewPanelOptions( Windowed: false )
        {
            SettingsPath = temporary.File( "settings.json" ),
            WindowedSample = false,
            RevealRecoveredInk = false
        };

        var panelServices = new PreviewPanelServices { Displays = new FakeDisplays( ), Composition = composition, ShortcutRegister = registrar.Register };

        using var panel = new PreviewPanel( panelOptions, ( ) => { }, session, panelServices );
        try
        {
            await panel.InitializeWindowsOwnerAsync( );

            Assert.False( panel.IsVisible );
            Assert.False( panel.IsInkVisible );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.Equal( previous.Snapshot.Info.Id, session.Snapshot.Info.Id );
            var draw = Assert.Single( registrar.Active );
            Assert.Equal( PreviewShortcut.Default, draw.Key );
            draw.Value.Delivery.Post( pressed: true );
            Assert.True( callbacks.TryDequeue( out var deliver ) );
            deliver( );
            EditingTestHost.Pump( );
            while ( composition.Pending.TryDequeue( out var frame ) )
            {
                frame.SetResult( );
                EditingTestHost.Pump( );
            }

            Assert.True( panel.IsDrawing );
            Assert.True( panel.IsInkVisible );
            Assert.False( panel.IsVisible );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
        }
    }
}
