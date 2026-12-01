using System.Text;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

// The in-process daemon must have pool time to answer within the real one-second protocol deadline.
[Collection( ReceivedCommandSocketCollection.Name )]
public sealed class ShortcutSetupTests
{
    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    private const string Schema = "org.gnome.settings-daemon.plugins.media-keys";

    private const string Custom = Schema + ".custom-keybinding:";

    [Theory]
    [InlineData( "/opt/wayscriber" )]
    [InlineData( "/opt/My App/mark'er's/wayscriber" )]
    [Trait( "Category", "Unix" )]
    public async Task GnomeAppliesAndReadsBackWithoutDuplicatingAnExistingEntryOrLosingOtherBindings( string launcher )
    {
        var state = new Dictionary<string, string>
        {
            [Schema + "/custom-keybindings"] = "['/other/', '/existing/']",
            [Custom + "/other//command"] = "'other-program'",
            [Custom + "/existing//command"] = GVariantStrings.Quote( Services.Shortcuts.HyprlandBindText.ToggleCommand( launcher ) ),
            [Custom + "/existing//binding"] = "'<Super>x'"
        };
        var writes = new List<string>( );

        Task<ProcessResult> Run( IReadOnlyList<string> args, CancellationToken stop )
        {
            var key = args[1] + "/" + args[2];
            if ( args[0] == "set" )
            {
                writes.Add( key );
                state[key] = args[3];
            }

            return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( state.GetValueOrDefault( key, "''" ) ), "" ) );
        }

        var setup = new ShortcutSetup( ShortcutBackend.Gnome, launcher, Run );
        Assert.Equal( "<Super>x", (await setup.ReadAsync( Stop )).Binding );
        await setup.ApplyAsync( "<Ctrl><Shift>g", Stop );
        await setup.ApplyAsync( "<Super>g", Stop );

        Assert.Equal( "<Super>g", (await setup.ReadAsync( Stop )).Binding );
        Assert.Equal( "['/other/', '/existing/']", state[Schema + "/custom-keybindings"] );
        Assert.DoesNotContain( Schema + "/custom-keybindings", writes );
        Assert.Equal( "'other-program'", state[Custom + "/other//command"] );
    }

    [Theory]
    [InlineData( "@as []" )]
    [InlineData( "[]" )]
    [Trait( "Category", "Unix" )]
    public async Task NewGnomeBindingIsRegisteredOnlyAfterItsFieldsAreWritten( string empty )
    {
        var calls = new List<IReadOnlyList<string>>( );
        var setup = new ShortcutSetup( ShortcutBackend.Gnome, "/opt/wayscriber", ( args, _ ) =>
        {
            calls.Add( args );

            return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( empty ), "" ) );
        } );

        await setup.ApplyAsync( null, Stop );

        Assert.Equal( "binding", calls[^2][2] );
        Assert.Equal( "'<Ctrl><Shift>g'", calls[^2][3] );
        Assert.Equal( "custom-keybindings", calls[^1][2] );
        Assert.Equal( "['/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/wayscriber-toggle/']", calls[^1][3] );
    }

    [Theory]
    [InlineData( ShortcutBackend.Portal )]
    [InlineData( ShortcutBackend.Manual )]
    public async Task PortalAndManualBackendsNeverRunDesktopCommands( ShortcutBackend backend )
    {
        var setup = new ShortcutSetup( backend, "/opt/wayscriber",
            ( _, _ ) => throw new InvalidOperationException( "unexpected desktop command" ),
            _ => Task.FromResult( new ReceivedCommandsReport( ReceivedCommandsState.DaemonNotRunning, [] ) ) );
        await setup.ApplyAsync( "<Super>g", Stop );

        Assert.Null( (await setup.ReadAsync( Stop )).Binding );
        Assert.Equal( "bind = CTRL SHIFT, G, exec, /opt/wayscriber --daemon-toggle", setup.ManualBinding );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task PortalReadUsesTheOwnersObservedBindingAndDoesNotExecuteOrClearAnything( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-shortcut-read-" );
        try
        {
            var setup = new ShortcutSetup( ShortcutBackend.Portal, "/opt/wayscriber",
                ( _, _ ) => throw new InvalidOperationException( "unexpected desktop command" ),
                stop => DaemonCommandHistory.ReadToggleShortcutAsync( root.FullName, stop ) );
            Assert.Equal( ReceivedCommandsState.DaemonNotRunning, (await setup.ReadAsync( Stop )).Observation!.State );
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            var state = new ToggleShortcutState( true, "<Super>g", null ) { Registered = true, TriggerDescription = "Alt+F10" };
            holder!.RegisterRequests( _ => throw new InvalidOperationException( "unexpected control" ), diagnostics: request =>
            {
                Assert.False( request.Clear );
                Assert.True( request.ShortcutOnly );
                request.Complete( [], toggleShortcut: state );
            } );
            var read = await setup.ReadAsync( Stop );

            Assert.Equal( ReceivedCommandsState.Available, read.Observation!.State );
            Assert.Equal( "Alt+F10", read.Binding );
            Assert.Equal( state, read.Observation!.ToggleShortcut );
            Assert.Empty( read.Observation.Entries );
            Assert.Null( read.Observation.Performance );

            state = state with { Bound = false, TriggerDescription = "" };
            var unbound = await setup.ReadAsync( Stop );
            Assert.Equal( ReceivedCommandsState.Available, unbound.Observation!.State );
            Assert.False( unbound.Observation.ToggleShortcut!.Bound );
            state = state with { Registered = false, Failure = "portal refused" };
            var refused = await setup.ReadAsync( Stop );
            Assert.Equal( ReceivedCommandsState.Available, refused.Observation!.State );
            Assert.Equal( "portal refused", refused.Observation.ToggleShortcut!.Failure );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task FailureAndMalformedReadbackStopBeforeAnyWrite( )
    {
        var calls = 0;
        var setup = new ShortcutSetup( ShortcutBackend.Gnome, "/opt/wayscriber", ( _, _ ) =>
        {
            calls++;

            return Task.FromResult( new ProcessResult( 1, [], "permission denied", ProcessFailure.Timeout ) );
        } );
        var error = await Assert.ThrowsAsync<IOException>( ( ) => setup.ApplyAsync( null, Stop ) );
        Assert.Contains( "permission denied", error.Message );
        Assert.Contains( "Timeout", error.Message );
        Assert.Equal( 1, calls );
        Assert.Throws<IOException>( ( ) => GVariantStrings.ParseList( "['/ok/', arbitrary]" ) );
    }
}
