using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

public sealed class WindowListerTests
{
    /// <summary>DP-3 at 1920,0 in the layout, 2304x1296 logical, the region picker's output.</summary>
    private static readonly CaptureGeometry Output = new( "DP-3", 1920, 0, 2304, 1296, 3840,
        2160 );

    private const string Monitors = """
                                    [{"id":0,"name":"DP-1","x":0,"y":0,"activeWorkspace":{"id":1,"name":"1"},"specialWorkspace":{"id":0,"name":""}},
                                     {"id":1,"name":"DP-3","x":1920,"y":0,"activeWorkspace":{"id":2,"name":"2"},"specialWorkspace":{"id":0,"name":""}}]
                                    """;

    private static string Client( int x, int y, int width, int height, int monitor = 1, int workspace = 2, int focus = 5, bool floating = false,
        bool pinned = false, bool mapped = true, bool hidden = false, int fullscreen = 0, bool visible = true ) =>
        "{" +
        string.Join( ",", $"\"fullscreen\":{fullscreen}", $"\"visible\":{Bool( visible )}", $"\"mapped\":{Bool( mapped )}", $"\"hidden\":{Bool( hidden )}",
            $"\"at\":[{x},{y}]", $"\"size\":[{width},{height}]", $"\"workspace\":{{\"id\":{workspace},\"name\":\"{workspace}\"}}",
            $"\"floating\":{Bool( floating )}", $"\"monitor\":{monitor}", $"\"pinned\":{Bool( pinned )}", $"\"focusHistoryID\":{focus}" ) +
        "}";

    private static string Bool( bool value ) => value ? "true" : "false";

    /// <summary>
    /// Only windows DP-3 shows count: mapped, not hidden, on its active workspace or pinned. Floating windows sit above tiled ones, and the
    /// most recently focused above the rest; each is relative to the output and cut to it.
    /// </summary>
    [Fact]
    public void HyprlandListsTheShownWindowsTopmostFirstRelativeToTheOutput( )
    {
        var clients = "[" +
                      string.Join( ",", Client( 1930, 10, 1000, 800, focus: 2 ), Client( 2930, 10, 1000, 800, focus: 1 ),
                          Client( 2400, 300, 400, 300, floating: true, focus: 4 ), Client( 100, 100, 500, 500, monitor: 0, workspace: 1,
                              focus: 0 ), Client( 2000, 50, 300, 200, workspace: 3, focus: 0 ), Client( 2000, 50, 300, 200, workspace: 3, pinned: true,
                              focus: 3 ), Client( 2000, 50, 300, 200, hidden: true, focus: 0 ), Client( 2000, 50, 300, 200, mapped: false, focus: 0 ),
                          Client( 4000, 1000, 500, 500, focus: 6 ) ) +
                      "]";

        var windows = WindowLister.HyprlandWindows( Monitors, clients, Output );

        Assert.Equal( [
            new Rect2( 80, 50, 380, 250 ), new Rect2( 480, 300, 880, 600 ), new Rect2( 1010, 10, 2010, 810 ),
            new Rect2( 10, 10, 1010, 810 ), new Rect2( 2080, 1000, 2304, 1296 )
        ], windows );
    }

    /// <summary>A special workspace shown on the output covers its regular workspace, so its windows come first.</summary>
    [Fact]
    public void HyprlandPutsAShownSpecialWorkspaceFirst( )
    {
        var monitors = Monitors.Replace( "\"specialWorkspace\":{\"id\":0,\"name\":\"\"}}]", "\"specialWorkspace\":{\"id\":-98,\"name\":\"special:term\"}}]",
            StringComparison.Ordinal );

        var clients = "[" +
                      string.Join( ",", Client( 1930, 10, 1000, 800, focus: 0, floating: true ), Client( 2200, 200, 800, 600, workspace: -98, focus: 1 ) ) +
                      "]";

        var windows = WindowLister.HyprlandWindows( monitors, clients, Output );

        Assert.Equal( [new Rect2( 280, 200, 1080, 800 ), new Rect2( 10, 10, 1010, 810 )], windows );
    }

    /// <summary>
    /// A fullscreen window hides the rest of its workspace, so a floating window behind it is no candidate, however recently focused; a
    /// pinned window stays above it, and a window reported invisible never counts.
    /// </summary>
    [Fact]
    public void HyprlandFullscreenHidesTheRestOfItsWorkspace( )
    {
        var clients = "[" +
                      string.Join( ",", Client( 1920, 0, 2304, 1296, focus: 1, fullscreen: 1 ), Client( 2000, 50, 300, 200, floating: true, focus: 0 ),
                          Client( 2100, 100, 200, 200, pinned: true, focus: 2 ), Client( 2200, 400, 300, 300, focus: 0, visible: false ) ) +
                      "]";

        var windows = WindowLister.HyprlandWindows( Monitors, clients, Output );

        Assert.Equal( [new Rect2( 180, 100, 380, 300 ), new Rect2( 0, 0, 2304, 1296 )], windows );
    }

    /// <summary>
    /// A floating window placed on the output to the left reaches onto DP-3: the part it shows there counts, as long as its own workspace is
    /// shown. Tiled windows, and floating ones on a hidden workspace, stay off DP-3.
    /// </summary>
    [Fact]
    public void HyprlandCountsAFloatingWindowReachingInFromANeighbouringOutput( )
    {
        var clients = "[" +
                      string.Join( ",", Client( 1800, 100, 400, 300, monitor: 0, workspace: 1,
                          floating: true, focus: 0 ), Client( 1800, 500, 400, 300, monitor: 0, workspace: 1,
                          focus: 1 ), Client( 1800, 900, 400, 300, monitor: 0, workspace: 7,
                          floating: true, focus: 2 ) ) +
                      "]";

        var windows = WindowLister.HyprlandWindows( Monitors, clients, Output );

        Assert.Equal( [new Rect2( 0, 100, 280, 400 )], windows );

        // The listing keeps the window's whole size, which the ruler reports, beside the part this output shows.
        var listed = Assert.Single( WindowLister.HyprlandListing( Monitors, clients, Output ) );
        Assert.Equal( new ListedWindow( new( 0, 100, 280, 400 ), new( 400, 300 ) ), listed );
    }

    [Theory]
    [InlineData( 8192, true )]
    [InlineData( 8193, false )]
    public void TheCaptureAreaLimitDoesNotLimitAListedWindowsWholeSize( int width, bool capturable )
    {
        var client = Client( 1920, 0, width, 8192 );
        var listed = Assert.Single( WindowLister.HyprlandListing( Monitors, "[" + client + "]", Output ) );
        Assert.Equal( new Size2( width, 8192 ), listed.Size );
        Assert.Equal( new Rect2( 0, 0, Output.LogicalWidth, Output.LogicalHeight ), listed.Visible );

        using var document = JsonDocument.Parse( client );
        Assert.Equal( capturable, CaptureService.HyprlandRectangle( document.RootElement ) is not null );
    }

    [Theory]
    [InlineData( "[]", "[]" )]
    [InlineData( "not json", "[]" )]
    [InlineData( "[{\"id\":1,\"name\":\"DP-3\"}]", "{}" )]
    [InlineData( "[{\"id\":0,\"name\":\"HDMI-A-1\"}]", "[]" )]
    public void HyprlandWithoutTheOutputOrClientsListsNothing( string monitors, string clients ) =>
        Assert.Empty( WindowLister.HyprlandWindows( monitors, clients, Output ) );

    private const string SwayTree = """
                                    {"type":"root","nodes":[
                                      {"type":"output","name":"DP-1","current_workspace":"1","rect":{"x":0,"y":0,"width":1920,"height":1080},"nodes":[
                                        {"type":"workspace","name":"1","nodes":[{"type":"con","visible":true,"rect":{"x":0,"y":0,"width":1920,"height":1080},"nodes":[]}],
                                         "floating_nodes":[]}]},
                                      {"type":"output","name":"DP-3","current_workspace":"2","rect":{"x":1920,"y":0,"width":2304,"height":1296},"nodes":[
                                        {"type":"workspace","name":"2","nodes":[
                                           {"type":"con","layout":"splith","nodes":[
                                             {"type":"con","visible":true,"rect":{"x":1920,"y":0,"width":1152,"height":1296},"nodes":[]},
                                             {"type":"con","visible":true,"rect":{"x":3072,"y":0,"width":1152,"height":1296},"nodes":[]}]}],
                                         "floating_nodes":[
                                           {"type":"floating_con","visible":true,"rect":{"x":2020,"y":100,"width":400,"height":300},"nodes":[]},
                                           {"type":"floating_con","visible":true,"rect":{"x":2120,"y":200,"width":400,"height":300},"nodes":[]},
                                           {"type":"floating_con","visible":false,"rect":{"x":2220,"y":300,"width":400,"height":300},"nodes":[]}]},
                                        {"type":"workspace","name":"3","nodes":[{"type":"con","visible":false,"rect":{"x":1920,"y":0,"width":2304,"height":1296},"nodes":[]}],
                                         "floating_nodes":[]}]}]}
                                    """;

    /// <summary>
    /// Sway: the windows of the workspace DP-3 shows, floating above tiled and the later floating one on top; hidden ones and other
    /// workspaces are left out.
    /// </summary>
    [Fact]
    public void SwayListsTheVisibleWorkspacesWindowsTopmostFirst( )
    {
        var windows = WindowLister.SwayWindows( SwayTree, Output );

        Assert.Equal( [
            new Rect2( 200, 200, 600, 500 ), new Rect2( 100, 100, 500, 400 ), new Rect2( 0, 0, 1152, 1296 ),
            new Rect2( 1152, 0, 2304, 1296 )
        ], windows );
    }

    [Theory]
    [InlineData( "{}" )]
    [InlineData( "not json" )]
    [InlineData( "{\"type\":\"root\",\"nodes\":[{\"type\":\"output\",\"name\":\"DP-3\",\"current_workspace\":\"9\",\"nodes\":[]}]}" )]
    public void SwayWithoutTheOutputsWorkspaceListsNothing( string tree ) => Assert.Empty( WindowLister.SwayWindows( tree, Output ) );

    /// <summary>Outside Hyprland and Sway there is no IPC to ask, so the picker selects regions only.</summary>
    [Fact]
    public async Task AnUnnamedOutputListsNothing( ) =>
        Assert.Empty( await new WindowLister( ).ListAsync( new( null, 0, 0, 100, 100, 100,
            100 ), TestContext.Current.CancellationToken ) );
}
