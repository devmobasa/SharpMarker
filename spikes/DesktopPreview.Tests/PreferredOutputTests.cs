using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction.Chrome;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreferredOutputTests
{
    [AvaloniaFact]
    public async Task StartupAndReloadRespectManualSelectionUntilThePreferenceChanges( )
    {
        using var host = CreateHost( );
        Save( host, External.OutputName!.ToLowerInvariant( ) );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( External, host.Panel.SelectedDisplay );

        host.Panel.SelectDisplay( Primary.Id );
        host.Draw( );
        Save( host, External.OutputName, scale: ReloadedToolbarScale );
        await host.Panel.ReloadProfileAsync( );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => host.Session.Preferences.Authored.Toolbar.Scale == ReloadedToolbarScale,
            "the toolbar scale to load" );

        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        Assert.True( host.Panel.IsDrawing );

        Save( host, MissingOutput );
        await host.Panel.ReloadProfileAsync( );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => host.Session.Preferences.Authored.Overlay.PreferredOutput == MissingOutput,
            "the missing preferred output to load" );

        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        Assert.True( host.Panel.IsDrawing );

        Save( host, External.OutputName );
        await host.Panel.ReloadProfileAsync( );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => host.Session.Preferences.Authored.Overlay.PreferredOutput == External.OutputName,
            "the external preferred output to load" );

        Assert.Equal( External, host.Panel.SelectedDisplay );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );
        host.Draw( );
        Assert.Equal( External.Bounds.Position, host.Displays.Window!.Position );
        await host.Panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task DisconnectCancelsReadinessAndReturningPreferenceKeepsInkHidden( )
    {
        using var host = CreateHost( );
        Save( host, External.OutputName );
        await host.Panel.InitializeWindowsProfileAsync( );
        host.Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Assert.Single( host.Composition.Pending );

        host.Displays.Items = [Primary];
        host.Panel.RefreshDisplays( );
        host.Complete( );
        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );

        host.Displays.Items = [Primary, External];
        host.Panel.RefreshDisplays( );
        Assert.Equal( External, host.Panel.SelectedDisplay );
        Assert.False( host.Panel.IsInkVisible );

        Save( host, null );
        await host.Panel.ReloadProfileAsync( );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => host.Session.Preferences.Authored.Overlay.PreferredOutput is null,
            "the preferred output to be cleared" );

        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        await host.Panel.SettingsSaved;
    }

    [AvaloniaTheory]
    [InlineData( null )]
    [InlineData( MissingOutput )]
    public async Task AutomaticSelectionFollowsThePrimaryWhileTheFallbackRemainsConnected( string? preferred )
    {
        using var host = CreateHost( );
        Save( host, preferred );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( Primary, host.Panel.SelectedDisplay );

        var selections = new List<PreviewDisplay?>( );
        host.Panel.MonitorDiscoveryChanged += ( _, _ ) => selections.Add( host.Panel.SelectedDisplay );
        host.Displays.Items = [External];
        host.Panel.RefreshDisplays( );
        Assert.Equal( External, host.Panel.SelectedDisplay );
        host.Draw( );

        host.Displays.Items = [External, Primary];
        host.Panel.RefreshDisplays( );
        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        Assert.False( host.Panel.IsInkVisible );
        Assert.False( host.Displays.HasInput );

        var previous = Primary with { IsPrimary = false };
        var current = External with { IsPrimary = true };
        host.Displays.Items = [previous, current];
        host.Panel.RefreshDisplays( );
        Assert.Equal( current, host.Panel.SelectedDisplay );
        host.Panel.SelectDisplay( previous.Id );
        host.Panel.RefreshDisplays( );
        Assert.Equal( previous, host.Panel.SelectedDisplay );
        Assert.Equal( new[] { External, Primary, current, previous }, selections );
        await host.Panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task DiscoveryDistinguishesIdenticalModelsAndExcludesAmbiguousNames( )
    {
        using var host = CreateHost( );
        var discovered = host.Panel.ReadMonitorDiscovery( );
        Assert.True( discovered.Available );
        Assert.Equal( new[] { Primary.OutputName, External.OutputName }, discovered.Outputs.Select( output => output.Name ) );
        Assert.All( discovered.Outputs, output => Assert.Equal( Primary.Name, output.Description ) );
        Assert.NotEqual( discovered.Outputs[0].Id, discovered.Outputs[1].Id );

        host.Displays.Items = [External, Primary];
        Assert.Equal( discovered.Outputs.Reverse( ), host.Panel.ReadMonitorDiscovery( ).Outputs );

        var duplicate = External with { Id = 30 };
        var unnamed = External with { Id = 40, OutputName = null };
        host.Displays.Items = [duplicate, Primary, External, unnamed];
        Assert.Equal( discovered.Outputs[0], Assert.Single( host.Panel.ReadMonitorDiscovery( ).Outputs ) );
        Save( host, External.OutputName );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( Primary, host.Panel.SelectedDisplay );
        await host.Panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task ReassignedAliasRemainsALegacyHintUntilTheDisplayIsExplicitlySaved( )
    {
        using var host = CreateHost( );
        var original = Identified( External, TargetB );
        var primary = Identified( Primary, TargetA );
        host.Displays.Items = [primary, original];
        Save( host, External.OutputName );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( original, host.Panel.SelectedDisplay );

        var reassigned = primary with { OutputName = External.OutputName };
        var reconnected = original with { Id = 30, OutputName = Primary.OutputName };
        host.Displays.Items = [reassigned, reconnected];
        host.Panel.RefreshDisplays( );
        await host.Panel.SettingsSaved;
        Assert.Equal( reassigned, host.Panel.SelectedDisplay );
        var store = new ConfigurationStore( AppPaths.ForProfile( host.ProfileDirectory ) );
        Assert.Equal( External.OutputName, store.Load( ).Config.Overlay.PreferredOutput );

        var confirmed = new WindowsDisplayPreference( TargetB, External.Name ).Encode( );
        Save( host, confirmed );
        await host.Panel.ReloadProfileAsync( );

        await PreviewTestDispatcher.WaitUntilAsync( ( ) => host.Session.Preferences.Authored.Overlay.PreferredOutput == confirmed,
            "the confirmed preferred output to load" );

        Assert.Equal( reconnected, host.Panel.SelectedDisplay );
        Assert.Equal( confirmed, store.Load( ).Config.Overlay.PreferredOutput );
    }

    [AvaloniaFact]
    public async Task StableChoiceFollowsTheTargetToItsCurrentHandleAndBounds( )
    {
        using var host = CreateHost( );
        var primary = Identified( Primary, TargetA );
        var original = Identified( External, TargetB );
        host.Displays.Items = [primary, original];
        var saved = new WindowsDisplayPreference( TargetB.ToLowerInvariant( ), External.Name ).Encode( );
        Save( host, saved );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( original, host.Panel.SelectedDisplay );
        var discovery = host.Panel.ReadMonitorDiscovery( );
        var originalId = Assert.Single( discovery.Outputs, output => output.Name == original.OutputName ).Id;

        host.Displays.Items = [primary];
        host.Panel.RefreshDisplays( );
        Assert.Equal( primary, host.Panel.SelectedDisplay );

        var connected = original with { Id = 30, OutputName = MissingOutput, Bounds = new( -1024, 160, 1024, 768 ), BackingScale = 2, LayoutScale = 2 };
        connected = Identified( connected, TargetB );
        host.Displays.Items = [primary, connected];
        host.Panel.RefreshDisplays( );
        Assert.Equal( connected, host.Panel.SelectedDisplay );
        var reappeared = Assert.Single( host.Panel.ReadMonitorDiscovery( ).Outputs, output => output.Name == connected.OutputName );
        Assert.Equal( originalId, reappeared.Id );
        Assert.Equal( connected.WindowsIdentity, reappeared.WindowsIdentity );
        host.Draw( );
        Assert.Equal( connected.Bounds.Position, host.Displays.Window!.Position );
        await host.Panel.SettingsSaved;
    }

    [AvaloniaFact]
    public async Task DuplicateOrMirroredTargetsFallBackWithoutRepinning( )
    {
        using var host = CreateHost( );
        var original = Identified( External, TargetB );
        var duplicate = Identified( Primary, TargetB );
        host.Displays.Items = [duplicate, original];
        var saved = new WindowsDisplayPreference( TargetB, External.Name ).Encode( );
        Save( host, saved );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Equal( duplicate, host.Panel.SelectedDisplay );

        var mirrored = original with { WindowsIdentity = original.WindowsIdentity! with { Status = WindowsDisplayIdentityStatus.Mirrored, TargetId = null } };
        host.Displays.Items = [Identified( Primary, TargetA ), mirrored];
        host.Panel.RefreshDisplays( );
        Assert.Equal( Primary.Id, host.Panel.SelectedDisplay!.Id );
        Assert.Equal( WindowsDisplayIdentityStatus.Mirrored,
            Assert.Single( host.Panel.ReadMonitorDiscovery( ).Outputs, output => output.Name == External.OutputName ).WindowsIdentity!.Status );
        await host.Panel.SettingsSaved;
        var store = new ConfigurationStore( AppPaths.ForProfile( host.ProfileDirectory ) );
        Assert.Equal( saved, store.Load( ).Config.Overlay.PreferredOutput );
    }

    [AvaloniaFact]
    public async Task CopiedDiagnosticsShowsCurrentGeometryWithoutTheTargetIdentity( )
    {
        using var host = CreateHost( );
        var output = Identified( External, TargetB );
        host.Displays.Items = [Identified( Primary, TargetA ), output];
        var saved = new WindowsDisplayPreference( TargetB, External.Name ).Encode( );
        Save( host, saved );
        await host.Panel.InitializeWindowsProfileAsync( );

        var report = host.Panel.DescribeWindowsPreviewReport( );
        Assert.Contains( $"Selected display: {External.Name} ({External.OutputName})", report, StringComparison.Ordinal );
        Assert.Contains( $"bounds {External.Bounds}", report, StringComparison.Ordinal );
        Assert.DoesNotContain( saved, report, StringComparison.Ordinal );
        Assert.DoesNotContain( TargetB, report, StringComparison.Ordinal );
        Assert.DoesNotContain( $"Selected display: {External.Id};", report, StringComparison.Ordinal );
        var discovery = Assert.Single( host.Panel.ReadMonitorDiscovery( ).Outputs, item => item.Name == External.OutputName );
        Assert.Equal( TargetB, discovery.WindowsIdentity!.TargetId );
    }

    [AvaloniaFact]
    public async Task StatusUsesTheSelectedOutputWithoutOfferingSeveralMonitorActions( )
    {
        using var host = CreateHost( );
        host.Panel.SelectDisplay( External.Id );
        host.Draw( );

        var controller = host.Session.Controller;
        Assert.Equal( External.OutputName, controller.State.ActiveOutputName );
        Assert.Equal( 2, controller.State.OutputCount );
        Assert.Equal( 1, controller.State.ViewCount );
        Assert.False( controller.OutputMoveAvailability( next: true ).Available );
        Assert.False( controller.Availability( PaletteCommandNames.UseSeveralMonitors ).Available );

        var label = Assert.Single( StatusSegments( host ), segment => segment.Label == External.OutputName );
        Assert.Equal( StatusAction.None, label.Action );
        Assert.Null( label.Tooltip );

        host.Displays.Items = [External];
        host.Panel.RefreshDisplays( );
        Assert.DoesNotContain( StatusSegments( host ), segment => segment.Label == External.OutputName );
        Save( host, null, showOutputAlways: true );
        await host.Panel.InitializeWindowsProfileAsync( );
        Assert.Contains( StatusSegments( host ), segment => segment.Label == External.OutputName );
        await host.Panel.SettingsSaved;
    }

    private static IEnumerable<StatusSegment> StatusSegments( DisplayTestHost host ) => host.Session.Controller.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .SelectMany( status => status.Segments );

    private static DisplayTestHost CreateHost( )
    {
        var host = new DisplayTestHost( );
        host.Displays.SupportsPreferredOutput = true;
        host.Displays.Items = [Primary, External];
        host.Panel.RefreshDisplays( );

        return host;
    }

    private static void Save( DisplayTestHost host, string? output, float scale = 1, bool showOutputAlways = false )
    {
        var store = new ConfigurationStore( AppPaths.ForProfile( host.ProfileDirectory ) );
        var loaded = store.Load( );
        var config = loaded.Config with
        {
            Overlay = loaded.Config.Overlay with { PreferredOutput = output, ShowActiveOutputAlways = showOutputAlways },
            Toolbar = loaded.Config.Toolbar with { Scale = scale }
        };
        Assert.True( store.Save( config, loaded.Version ).Success );
    }

    private static PreviewDisplay Identified( PreviewDisplay display, string id )
    {
        var bounds = display.Bounds;

        return display with
        {
            WindowsIdentity = new( WindowsDisplayIdentityStatus.Identified, id, new( bounds.X, bounds.Y, bounds.Width, bounds.Height ), display.IsPrimary )
        };
    }

    private static readonly string TargetA = new( 'A', 64 );

    private static readonly string TargetB = new( 'B', 64 );

    private static readonly PreviewDisplay Primary = DisplayTestHost.BuiltIn with
    {
        IsBuiltIn = false,
        Name = "Identical model",
        OutputName = @"\\.\DISPLAY1"
    };

    private static readonly PreviewDisplay External = DisplayTestHost.External with
    {
        Name = Primary.Name,
        OutputName = @"\\.\DISPLAY2"
    };

    private const string MissingOutput = @"\\.\DISPLAY99";

    private const float ReloadedToolbarScale = 1.25f;
}
