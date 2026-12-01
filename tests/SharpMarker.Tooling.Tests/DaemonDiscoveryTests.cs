using System.Text;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class DaemonDiscoveryTests
{
    private static void Entry( Workspace work, int pid, string executable, params string[] arguments )
    {
        var folder = Path.Combine( work.Root, "proc", pid.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
        Directory.CreateDirectory( folder );
        File.CreateSymbolicLink( Path.Combine( folder, "exe" ), executable );
        Directory.CreateSymbolicLink( Path.Combine( folder, "cwd" ), work.Root );
        File.WriteAllBytes( Path.Combine( folder, "cmdline" ), Encoding.UTF8.GetBytes( string.Join( '\0', [executable, .. arguments] ) + '\0' ) );
        File.WriteAllText( Path.Combine( folder, "environ" ), "PATH=/usr/bin\0WAYLAND_DISPLAY=private-1\0VALUE=a=b\0" );

        WriteStat( work, pid, 1 );
    }

    private static void WriteStat( Workspace work, int pid, int parent )
    {
        var folder = Path.Combine( work.Root, "proc", pid.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
        File.WriteAllText( Path.Combine( folder, "stat" ),
            $"{pid} (name ) with spaces) S {parent} {pid} {pid} " + string.Join( ' ', Enumerable.Repeat( "0", 15 ) ) + " 1234 0\n" );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void ForkedDaemonChildrenAreExcludedWithoutHidingIndependentProcesses( bool daemonsOnly )
    {
        using var work = new Workspace( );
        var releases = Path.Combine( work.Root, "releases" );
        var binary = Path.Combine( releases, "release.old", "wayscriber" );
        Directory.CreateDirectory( Path.GetDirectoryName( binary )! );

        // The child sorts before its parent; a grandchild must also be excluded from the complete scan.
        Entry( work, 100, binary, "--daemon", "--session", "" );
        Entry( work, 110, binary, "--daemon", "--session", "" );
        Entry( work, 200, binary, "--daemon", "--session", "" );
        WriteStat( work, 100, 200 );
        WriteStat( work, 110, 100 );

        Entry( work, 300, binary, "--daemon", "--session", "" );
        Entry( work, 400, binary, "--daemon", "--session", "other" );
        Entry( work, 500, Path.Combine( releases, "release.next", "wayscriber" ), "--daemon", "--session", "" );
        Entry( work, 600, binary, "--active" );
        WriteStat( work, 400, 200 );
        WriteStat( work, 500, 200 );
        WriteStat( work, 600, 200 );

        // A parent outside the daemon matches must not hide its daemon child.
        Entry( work, 800, binary, "--active" );
        Entry( work, 900, binary, "--daemon", "--session", "" );
        WriteStat( work, 900, 800 );
        var proc = new ProcReader( Path.Combine( work.Root, "proc" ) );
        int[] expected = daemonsOnly ? [200, 300, 400, 500, 900] : [200, 300, 400, 500, 600, 800, 900];

        var found = proc.FindDaemons( releases, daemonsOnly );

        Assert.Equal( expected, found.Select( daemon => daemon.Identity.Pid ) );
    }

    [Fact]
    public void OnlyThisUsersReleaseDaemonsAreMatchedWithTheirExactArgumentsAndEnvironment( )
    {
        using var work = new Workspace( );
        var releases = Path.Combine( work.Root, "releases" );
        var binary = Path.Combine( releases, "release.old", "wayscriber" );
        Directory.CreateDirectory( Path.GetDirectoryName( binary )! );
        Entry( work, 101, binary, "--daemon", "--session", "" );
        Entry( work, 102, binary + " (deleted)", "-d", "--mode", "white" );
        Entry( work, 103, binary, "--active" );
        Entry( work, 104, binary, "--active", "--", "--daemon" );
        Entry( work, 105, Path.Combine( work.Root, "legacy/release.old/wayscriber" ), "--daemon" );
        Entry( work, 106, Path.Combine( releases, "release.old/wayscriber-configurator" ), "--daemon" );
        var proc = new ProcReader( Path.Combine( work.Root, "proc" ) );
        var found = proc.FindDaemons( releases );
        Assert.Equal( new[] { 101, 102 }, found.Select( daemon => daemon.Identity.Pid ) );
        Assert.Equal( new[] { "--daemon", "--session", "" }, found[0].Arguments );
        Assert.Equal( "private-1", found[0]
            .Environment["WAYLAND_DISPLAY"] );

        Assert.Equal( "a=b", found[0]
            .Environment["VALUE"] );

        Assert.Equal( "1234", found[0].Identity.Started );
        Assert.Equal( work.Root, found[0].Directory );
        Assert.Empty( proc.FindDaemons( releases, user: LinuxFiles.CurrentUser + 1 ) );
        Assert.Equal( new[] { 101, 102, 103, 104 }, proc
            .FindDaemons( releases, daemonsOnly: false )
            .Select( item => item.Identity.Pid ) );
    }

    [Fact]
    public void PruneKeepsALiveReleaseEvenWhenItsArgumentsOrEnvironmentCannotBeDecoded( )
    {
        using var work = new Workspace( );
        var releases = Path.Combine( work.Root, "releases" );
        var binary = Path.Combine( releases, "release.old", "wayscriber" );
        Directory.CreateDirectory( Path.GetDirectoryName( binary )! );
        Entry( work, 101, binary, "--active" );
        File.WriteAllBytes( Path.Combine( work.Root, "proc/101/environ" ), [255] );
        File.Delete( Path.Combine( work.Root, "proc/101/cmdline" ) );
        var proc = new ProcReader( Path.Combine( work.Root, "proc" ) );

        Assert.Equal( new[] { Path.GetDirectoryName( binary )! }, proc.FindReleasesInUse( releases ) );
    }

    [Fact]
    public void ANonUtf8DaemonIsStillDiscoveredAndARestartKeepsOnlyRepresentableEnvironment( )
    {
        using var work = new Workspace( );
        var releases = Path.Combine( work.Root, "releases" );
        var binary = Path.Combine( releases, "release.old", "wayscriber" );
        Directory.CreateDirectory( Path.GetDirectoryName( binary )! );
        Entry( work, 101, binary, "--daemon" );
        Entry( work, 102, binary, "--daemon", "--session" );
        var folder = Path.Combine( work.Root, "proc" );
        File.WriteAllBytes( Path.Combine( folder, "101/environ" ), [.. "GOOD=1\0BAD="u8, 0xff, 0, .. "N"u8, 0xfe, .. "=x\0"u8] );
        File.WriteAllBytes( Path.Combine( folder, "102/cmdline" ), [.. Encoding.UTF8.GetBytes( binary ), 0, .. "--daemon\0--session\0/s"u8, 0xff, 0] );
        var proc = new ProcReader( folder );

        var found = proc.FindDaemons( releases );

        Assert.Equal( new[] { 101, 102 }, found.Select( daemon => daemon.Identity.Pid ) );
        Assert.True( found[0].ArgumentsExact );
        Assert.Equal( new Dictionary<string, string> { ["GOOD"] = "1" }, found[0].Environment );
        Assert.Equal( new[] { "BAD", "N\uFFFD" }, found[0].UnrepresentableEnvironment );
        Assert.False( found[1].ArgumentsExact );
        Assert.Equal( new[] { "--daemon", "--session", "/s\uFFFD" }, found[1].Arguments );
        Assert.Equal( new[] { Path.GetDirectoryName( binary )! }, proc.FindReleasesInUse( releases ) );
    }
}
