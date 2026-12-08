using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ForegroundReturnTests
{
    [AvaloniaFact]
    public async Task TwoWayF6ArmsBeforeInputReleaseAndReturnsOnlyAfterReadiness( )
    {
        using var host = await DrawAsync( twoWayF6: true );
        var armedWhileDrawing = false;
        host.Registrar.Registering = gesture =>
        {
            if ( gesture == ShortcutBindingHost.F6 )
            {
                armedWhileDrawing = host.Displays.HasInput;
            }
        };

        EnterPassthrough( host );
        Assert.True( armedWhileDrawing );
        Assert.Contains( ShortcutBindingHost.F6, host.Registrar.Active.Keys );
        Assert.Contains( $"F6 or {ShortcutBindingHost.DefaultLabel}", host.Panel.ReturnToDrawInstruction );
        host.Deliver( ShortcutBindingHost.F6, true );

        Assert.False( host.Displays.HasInput );
        Assert.Equal( 1, host.Displays.ForegroundRequests );
        Assert.DoesNotContain( ShortcutBindingHost.F6, host.Registrar.Active.Keys );
        host.Complete( );

        Assert.True( host.Displays.HasInput );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 1, host.Displays.ForegroundRequests );
        Assert.Contains( PreviewShortcut.Default, host.Registrar.Active.Keys );
    }

    [AvaloniaFact]
    public async Task RegistrationConflictLeavesTheModifiedReturnUsable( )
    {
        using var host = await DrawAsync( twoWayF6: true );
        host.Registrar.Unavailable.Add( ShortcutBindingHost.F6 );

        EnterPassthrough( host );
        Assert.Contains( "F6 is unavailable", host.Panel.DisplayStatus );
        Assert.Contains( ShortcutBindingHost.DefaultLabel, host.Panel.ReturnToDrawInstruction );
        Assert.DoesNotContain( ShortcutBindingHost.F6, host.Registrar.Active.Keys );

        host.Deliver( PreviewShortcut.Default, true );
        host.Complete( );
        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 1, host.Displays.ForegroundRequests );
    }

    [AvaloniaTheory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public async Task DeniedOrLostForegroundPreservesClickThroughAndSupportsTrayRetry( bool refused, bool lostAtInputEnable )
    {
        using var host = await DrawAsync( twoWayF6: true );
        EnterPassthrough( host );
        host.Displays.ForegroundGranted = !refused;

        host.Deliver( ShortcutBindingHost.F6, true );
        if ( !refused )
        {
            if ( lostAtInputEnable )
            {
                host.Displays.InputChanged = drawing => host.Displays.ForegroundOwned = !drawing;
            }
            else
            {
                host.Displays.ForegroundOwned = false;
            }

            host.Complete( );
        }

        Assert.True( host.Panel.IsInkVisible );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( 1, host.Displays.ForegroundRequests );
        Assert.Contains( "foreground", host.Panel.DisplayStatus );
        Assert.Contains( "Draw", host.Panel.DisplayStatus );

        host.Displays.InputChanged = null;
        host.Displays.ForegroundGranted = true;
        host.Panel.ToggleDrawing( );
        host.Complete( );

        Assert.True( host.Panel.IsDrawing );
        Assert.Equal( 2, host.Displays.ForegroundRequests );
    }

    [AvaloniaFact]
    public async Task DeactivationCancelsThePendingReturnEvenIfForegroundComesBackBeforeTheFrame( )
    {
        using var host = await DrawAsync( twoWayF6: true );
        EnterPassthrough( host );
        host.Deliver( ShortcutBindingHost.F6, true );
        EditingTestHost.Pump( );
        Assert.NotEmpty( host.Composition.Pending );

        host.Displays.ForegroundOwned = false;
        host.Displays.Window!.PlatformImpl!.Deactivated!( );
        host.Displays.ForegroundOwned = true;
        host.Complete( );

        Assert.True( host.Panel.IsInkVisible );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
        Assert.Equal( 1, host.Displays.ForegroundRequests );
    }

    [AvaloniaFact]
    public async Task DeactivationDuringNativeInputEnableCannotReviveAHeldReturn( )
    {
        using var host = await DrawAsync( twoWayF6: true );
        Assert.True( await host.Panel.Shortcuts.ApplyShortcutAsync( PreviewShortcutAction.Hold, ShortcutBindingTests.Hold ) );
        EnterPassthrough( host );
        host.Deliver( ShortcutBindingTests.Hold, true );
        host.Displays.InputChanged = drawing =>
        {
            if ( drawing )
            {
                host.Displays.ForegroundOwned = false;
                host.Displays.Window!.PlatformImpl!.Deactivated!( );
            }
        };

        host.Complete( );

        Assert.True( host.Session.Controller.PassingThrough );
        Assert.True( host.Panel.IsInkVisible );
        Assert.False( host.Panel.IsDrawing );
        Assert.False( host.Displays.HasInput );
    }

    [AvaloniaFact]
    public async Task RefusedForegroundHidesAnOverlayThatCannotRestoreNativeClickThrough( )
    {
        using var host = await DrawAsync( );
        EnterPassthrough( host );
        host.Displays.ForegroundGranted = false;
        host.Displays.NativePassthroughAvailable = false;
        host.Deliver( PreviewShortcut.Default, true );

        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.Contains( "Ink is hidden", host.Panel.DisplayStatus );
        Assert.Contains( "Draw", host.Panel.DisplayStatus );
    }

    [AvaloniaTheory]
    [InlineData( nameof( PreviewLifecycleSignal.DisplaysSleep ) )]
    [InlineData( nameof( PreviewLifecycleSignal.SessionInactive ) )]
    [InlineData( nameof( PreviewLifecycleSignal.MachineSleep ) )]
    public async Task SuspensionRetiresF6AndItsQueuedReturn( string signal )
    {
        using var host = await DrawAsync( twoWayF6: true );
        EnterPassthrough( host );
        host.Registrar.Active[ShortcutBindingHost.F6].Delivery.Post( true );

        host.Source.Send( Enum.Parse<PreviewLifecycleSignal>( signal ) );
        EditingTestHost.Pump( );
        host.Flush( );

        Assert.False( host.Panel.IsInkVisible );
        Assert.DoesNotContain( ShortcutBindingHost.F6, host.Registrar.Active.Keys );
        Assert.Contains( PreviewShortcut.Default, host.Registrar.Active.Keys );
        Assert.Equal( 0, host.Displays.ForegroundRequests );
    }

    [AvaloniaFact]
    public async Task CaptureRearmsOnlyWhenVisibleAndHideOrExitRetiresF6( )
    {
        using var host = await DrawAsync( twoWayF6: true );
        EnterPassthrough( host );
        var initial = host.Registrar.Active[ShortcutBindingHost.F6];

        using ( host.Panel.SuppressAcquisition( ) )
        {
            Assert.False( host.Panel.IsInkVisible );
            Assert.DoesNotContain( ShortcutBindingHost.F6, host.Registrar.Active.Keys );
        }

        Assert.True( host.Panel.IsInkVisible );
        Assert.NotSame( initial, host.Registrar.Active[ShortcutBindingHost.F6] );
        host.Panel.HideOverlay( );
        Assert.DoesNotContain( ShortcutBindingHost.F6, host.Registrar.Active.Keys );

        host.Panel.PassThrough( );
        Assert.Contains( ShortcutBindingHost.F6, host.Registrar.Active.Keys );
        host.Panel.Dispose( );
        Assert.Empty( host.Registrar.Active );
    }

    private static async Task<ShortcutBindingHost> DrawAsync( bool twoWayF6 = false )
    {
        var host = new ShortcutBindingHost( windowsReturn: true, twoWayF6 );
        try
        {
            await host.InitializeAsync( );
            host.Deliver( PreviewShortcut.Default, true );
            host.Deliver( PreviewShortcut.Default, false );
            host.Complete( );
            Assert.True( host.Panel.IsDrawing );

            return host;
        }
        catch
        {
            host.Dispose( );

            throw;
        }
    }

    private static void EnterPassthrough( ShortcutBindingHost host )
    {
        host.Session.Execute( CommandNames.TogglePassthrough );
        Assert.True( host.Session.Controller.PassingThrough );
        Assert.False( host.Displays.HasInput );
    }
}
