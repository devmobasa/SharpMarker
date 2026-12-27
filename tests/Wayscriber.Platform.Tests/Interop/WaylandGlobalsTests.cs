using System.Xml.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

/// <summary>
/// The globals the diagnostics report lists are exactly the ones the connection binds, and reading them binds nothing. Every interface
/// in the repository's protocol files is advertised, so a newly bound global that the list leaves out fails here.
/// </summary>
[Collection( "Native environment" )]
public sealed class WaylandGlobalsTests
{
    [Fact( Timeout = 10_000 )]
    public async Task TheConnectionBindsExactlyTheGlobalsTheReportLists( )
    {
        await Task.Yield( );
        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        var all = Everything( );
        var bound = BoundGlobals( all, scrollPassthrough: true );

        // With both scroll-injection protocols advertised, wlr virtual pointer is preferred over KWin fake input.
        Assert.Contains( "zwlr_virtual_pointer_manager_v1", bound );
        Assert.DoesNotContain( "org_kde_kwin_fake_input", bound );

        var withoutWlr = all
            .Where( global => global.Interface != "zwlr_virtual_pointer_manager_v1" )
            .ToArray( );

        var fallbackBound = BoundGlobals( withoutWlr, scrollPassthrough: true );
        Assert.Contains( "org_kde_kwin_fake_input", fallbackBound );
        bound.UnionWith( fallbackBound );

        Assert.Equal( WaylandGlobals.Bound.Order( StringComparer.Ordinal ), bound.Order( StringComparer.Ordinal ) );
        Assert.Equal( WaylandGlobals.Bound.Length, WaylandGlobals.Bound.Distinct( ).Count( ) );
    }

    private static HashSet<string> BoundGlobals( FakeGlobal[] globals, bool scrollPassthrough )
    {
        using var compositor = new FakeWaylandCompositor( globals );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out var error ), error );
        using ( connection )
        {
            connection!.Initialize( tablet: true, FingerDrawingMode.UnlessPenNearby, scrollPassthrough, out var injector );
            injector?.Dispose( );
        }

        Assert.Null( compositor.Failure );

        return compositor
            .Requests.Where( request => request.StartsWith( "bind ", StringComparison.Ordinal ) )
            .Select( request => request.Split( ' ' )[1] )
            .ToHashSet( StringComparer.Ordinal );
    }

    [Fact( Timeout = 10_000 )]
    public async Task ReadingListsEachAdvertisedGlobalAtItsHighestVersionAndBindsNothing( )
    {
        await Task.Yield( );
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 1, "wl_compositor", 4 ), new FakeGlobal( 2, "wl_output", 2 ),
            new FakeGlobal( 3, "wl_output", 4 ), new FakeGlobal( 4, "wl_shm", 1 ) );

        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        var snapshot = WaylandGlobals.Read( compositor.SocketPath, cancellationToken: TestContext.Current.CancellationToken );

        Assert.True( snapshot.Connected, snapshot.Error );
        Assert.Equal( [new( "wl_compositor", 4 ), new( "wl_output", 4 ), new( "wl_shm", 1 )], snapshot.Globals );
        Assert.DoesNotContain( compositor.Requests, request => request.StartsWith( "bind ", StringComparison.Ordinal ) );
        Assert.Null( compositor.Failure );
    }

    [Fact]
    public void ADisplayThatCannotBeReachedSaysWhy( )
    {
        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        var snapshot = WaylandGlobals.Read( Path.Combine( Path.GetTempPath( ), "sm-no-such-wayland-" + Guid.NewGuid( ) ),
            cancellationToken: TestContext.Current.CancellationToken );

        Assert.False( snapshot.Connected );
        Assert.NotEmpty( snapshot.Error! );
        Assert.Empty( snapshot.Globals );
    }

    /// <summary>One global for every interface in the compiled protocol files, at the version each file declares.</summary>
    private static FakeGlobal[] Everything( )
    {
        var root = RepositoryRoot( );
        var files = Directory
            .EnumerateFiles( Path.Combine( root, "wayland-protocols" ), "*.xml" )
            .Concat(
            [
                Path.Combine( root, "tools", "protocols", "wlr-virtual-pointer-unstable-v1.xml" ),
                Path.Combine( root, "tools", "Wayscriber.Proofs", "Compositors", "fake-input.xml" )
            ] );

        var interfaces = files
            .SelectMany( file => XDocument
                .Load( file )
                .Descendants( "interface" ) )
            .Select( element => (Name: ( string ) element.Attribute( "name" )!, Version: ( uint ) element.Attribute( "version" )!) )
            .DistinctBy( entry => entry.Name )
            .ToArray( );

        return [.. interfaces.Select( ( entry, index ) => new FakeGlobal( ( uint ) index + 1, entry.Name, entry.Version, OutputOf( entry.Name ) ) )];
    }

    /// <summary>An output needs its monitor, which the connection asks the xdg-output manager about.</summary>
    private static FakeOutput? OutputOf( string name ) => name == "wl_output" ? new( "DP-1", 1920, 1080, 0, 0, 1920, 1080 ) : null;

    private static string RepositoryRoot( )
    {
        var directory = new DirectoryInfo( AppContext.BaseDirectory );
        while ( directory is not null && !File.Exists( Path.Combine( directory.FullName, "Wayscriber.slnx" ) ) )
        {
            directory = directory.Parent;
        }

        Assert.NotNull( directory );

        return directory.FullName;
    }
}
