using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ToggleShortcutPortalTests
{
    [Fact]
    public async Task PartialChangesPreserveTheToggleUntilItsOwnEntryChanges( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        var root = Directory.CreateTempSubdirectory( "sm-partial-shortcuts-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            var edges = new BlockingCollection<ShortcutEdge>( );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, edges.Add, _ => { }, NullLogger.Instance, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ) );
            var session = await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => shortcuts.Generation != 0 );
            var original = shortcuts.ToggleState;

            string[] otherIds =
            [
                "draw-hold",
                "draw-toggle",
                "draw-stroke",
                "toggle-passthrough",
                "unknown-shortcut"
            ];
            foreach ( var id in otherIds )
            {
                portal.ChangeShortcuts( session, (id, "Super+F9") );
                AssertToggleAfterEdge( portal, session, edges, shortcuts, original );
            }

            portal.ChangeShortcuts( session );
            AssertToggleAfterEdge( portal, session, edges, shortcuts, original );
            portal.ChangeToggle( session + "/other", "Super+F10" );
            AssertToggleAfterEdge( portal, session, edges, shortcuts, original );

            portal.ChangeShortcuts( session, ("draw-hold", "Super+F9"), ("toggle-overlay", "Super+F8") );
            var assigned = original with { TriggerDescription = "Super+F8" };
            AssertToggleAfterEdge( portal, session, edges, shortcuts, assigned );
            portal.ChangeToggle( session, null );
            AssertToggleAfterEdge( portal, session, edges, shortcuts, assigned with { Bound = false, TriggerDescription = null } );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// A toggle change the portal reports for a generation that has ended never lands, even one that passed the current-generation check
    /// just before the end, on the bus thread while another thread ended it. The test stands in for that stale read by putting the ended
    /// generation back as current, so the change reaches its write; the generation's end has already retired it, and the state stays as the
    /// end left it.
    /// </summary>
    [Fact]
    public async Task AToggleChangeThatRacedItsGenerationsEndDoesNotLand( )
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        var root = Directory.CreateTempSubdirectory( "sm-toggle-race-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            var edges = new BlockingCollection<ShortcutEdge>( );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, edges.Add, _ => { }, NullLogger.Instance, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ) );
            var session = await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => shortcuts.Generation != 0 );
            var generation = shortcuts.Generation;

            // The generation ends while its watchers still run, as the first step of its invalidation does.
            typeof( GlobalShortcuts ).GetMethod( "End", Private )!.Invoke( shortcuts, [generation] );
            var ended = shortcuts.ToggleState;
            Assert.False( ended.Bound );

            typeof( GlobalShortcuts ).GetField( "_current", Private )!.SetValue( shortcuts, generation );
            portal.ChangeToggle( session, "Super+F8" );

            AssertToggleAfterEdge( portal, session, edges, shortcuts, ended );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void AssertToggleAfterEdge( StandInShortcutPortal portal, string session, BlockingCollection<ShortcutEdge> edges,
        GlobalShortcuts shortcuts, ToggleShortcutState expected )
    {
        // The following edge on the same private connection fences delivery of the preceding change notification.
        portal.Edge( session, "toggle-overlay", true );
        Assert.True( edges.TryTake( out _, TimeSpan.FromSeconds( 10 ) ) );
        Assert.Equal( expected, shortcuts.ToggleState );
    }

    [Theory]
    [InlineData( null, "CTRL+SHIFT+g" )]
    [InlineData( "<Super>g", "LOGO+g" )]
    public async Task ToggleIsBoundAlongsideDrawingAndItsActivationTokenReachesTheOwner( string? preferred, string expected )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        var root = Directory.CreateTempSubdirectory( "sm-toggle-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            var edges = new BlockingCollection<ShortcutEdge>( );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, edges.Add, _ => { }, NullLogger.Instance, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ), preferred );
            var session = await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => shortcuts.Generation != 0 );

            Assert.Equal( expected, portal.PreferredTrigger );
            Assert.True( shortcuts.ToggleState.Bound );
            Assert.Equal( "Ctrl+Alt+K", shortcuts.ToggleState.TriggerDescription );
            portal.Edge( session, "toggle-overlay", true, "activation-from-portal" );
            Assert.True( edges.TryTake( out var edge, TimeSpan.FromSeconds( 10 ) ) );
            Assert.Equal( "activation-from-portal", edge.ActivationToken );
            Assert.Equal( "toggle-overlay", edge.Id );

            var original = shortcuts.Generation;
            shortcuts.Rebind( "<Alt>g" );
            Assert.Equal( 0, shortcuts.Generation );
            await Until( ( ) => shortcuts.Generation > original );
            Assert.Equal( "ALT+g", portal.PreferredTrigger );
            Assert.True( shortcuts.ToggleState.Bound );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "   " )]
    [InlineData( null )]
    public async Task RegisteredToggleWithoutAKeyIsADoctorWarning( string? description )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.TriggerDescription = description;
        var root = Directory.CreateTempSubdirectory( "sm-unassigned-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, _ => { }, _ => { }, NullLogger.Instance, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ) );
            await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => shortcuts.Generation != 0 );
            var report = DoctorSamples.Report( ) with
            {
                CommandsReceived = new( ReceivedCommandsState.Available, [] ) { ToggleShortcut = shortcuts.ToggleState }
            };
            var row = DoctorRows.Build( report, new EnglishDoctorText( ) )
                .Single( section => section.Id == DoctorSectionId.Portals ).Rows[^1];

            Assert.Equal( DoctorStatus.Warning, row.Status );
            Assert.Contains( "registered, no key assigned", row.Value );
            Assert.Contains( "Assign Show or hide overlay", row.Detail );

            portal.ChangeToggle( await portal.Bound, "Meta+F8" );
            await Until( ( ) => shortcuts.ToggleState.Bound );
            Assert.Equal( "Meta+F8", shortcuts.ToggleState.TriggerDescription );
            portal.ChangeToggle( await portal.Bound, "" );
            await Until( ( ) => !shortcuts.ToggleState.Bound );
            Assert.True( shortcuts.ToggleState.Registered );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AnUnconvertiblePreferenceIsOmittedAndLogged( )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        var root = Directory.CreateTempSubdirectory( "sm-invalid-trigger-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            var logger = new RecordingLogger( );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, _ => { }, _ => { }, logger, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ), "not_a_keysym" );
            await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => shortcuts.Generation != 0 );

            Assert.Null( portal.PreferredTrigger );
            Assert.Contains( logger.Warnings, message => message.Contains( "without a preferred trigger", StringComparison.Ordinal ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnOmittedOrRefusedToggleIsReportedWithoutStoppingTheDaemon( bool refuse )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.OmitToggle = !refuse;
        portal.BindResponse = refuse ? 2u : 0u;
        var root = Directory.CreateTempSubdirectory( "sm-toggle-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, _ => { }, _ => { }, NullLogger.Instance, ServiceText.English,
                _ => Task.FromResult<HyprlandEvents?>( null ) );
            await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            await Until( ( ) => refuse ? shortcuts.ToggleState.Failure is not null : shortcuts.Generation != 0 );

            Assert.False( shortcuts.ToggleState.Bound );
            Assert.Equal( refuse, shortcuts.ToggleState.Failure is not null );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>A refusal by a portal that could not be told the application's name says so, in the language of the service.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ARefusalNamesTheMissingRegistryOnlyWhereThereIsNone( bool withoutRegistry )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await StandInShortcutPortal.StartAsync( bus.Address );
        portal.WithoutRegistry = withoutRegistry;
        portal.BindResponse = 2;
        var root = Directory.CreateTempSubdirectory( "sm-toggle-" );
        try
        {
            var entry = Path.Combine( root.FullName, "wayscriber.desktop" );
            File.WriteAllText( entry, "[Desktop Entry]" );
            var text = new SimplifiedChineseServiceText( );
            using var shortcuts = new GlobalShortcuts( bus.Address, entry, _ => { }, _ => { }, NullLogger.Instance, text,
                _ => Task.FromResult<HyprlandEvents?>( null ) );

            await Until( ( ) => shortcuts.ToggleState.Failure is not null );

            Assert.Equal( withoutRegistry, shortcuts.ToggleState.Failure!.Contains( text.PortalTakesNoName, StringComparison.Ordinal ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static async Task Until( Func<bool> ready )
    {
        using var deadline = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );
        while ( !ready( ) )
        {
            await Task.Delay( 10, deadline.Token );
        }
    }
}
