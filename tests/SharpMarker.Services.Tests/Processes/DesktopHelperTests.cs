using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The desktop helper opens a URI when no portal answers. Only its start is bounded, and run by its systemd service the daemon starts it
/// in a transient scope of its own, so stopping or restarting the service cannot end an editor it opened. Stand-ins replace
/// <c>systemd-run</c> and the helper; nothing reaches the user's systemd or desktop.
/// </summary>
[SupportedOSPlatform( "linux" )]
public sealed class DesktopHelperTests
{
    private const string Page = "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0";

    /// <summary>Records its arguments, then becomes the command after <c>--</c>, as systemd-run does once the scope exists.</summary>
    private const string SystemdRun = "printf '%s\\n' \"$@\" > \"$0.args\"\nwhile [ \"$1\" != -- ]; do shift; done\nshift\nexec \"$@\"\n";

    [Theory]
    [InlineData( "0123", "executable", true )]
    [InlineData( null, "executable", false )]
    [InlineData( "", "executable", false )]
    [InlineData( "0123", "absent", false )]
    [InlineData( "0123", "not executable", false )]
    [Trait( "Category", "Linux" )]
    public void OnlyAServiceWithSystemdRunOnItsSearchPathStartsTheHelperInAScope( string? invocation, string systemdRun, bool scoped )
    {
        using var earlier = new StandInTool( "exit 0\n" );
        using var tool = new StandInTool( SystemdRun, "systemd-run" );
        if ( systemdRun == "absent" )
        {
            File.Delete( tool.Path );
        }
        else if ( systemdRun == "not executable" )
        {
            File.SetUnixFileMode( tool.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }

        var variables = new Dictionary<string, string?> { ["INVOCATION_ID"] = invocation, ["PATH"] = earlier.Folder + ":" + tool.Folder };

        var helper = DesktopHelper.For( "xdg-open", name => variables.GetValueOrDefault( name ) );

        Assert.Equal( new DesktopHelper( "xdg-open", scoped ? tool.Path : null ), helper );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AScopedHelperStartsThroughSystemdRunWithTheUriAsItsOneArgument( )
    {
        using var systemdRun = new StandInTool( SystemdRun, "systemd-run" );
        using var helper = new StandInTool( "printf '%s\\n' \"$#\" \"$1\" > \"$0.args\"\n" );

        Assert.Null( await new DesktopHelper( helper.Path, systemdRun.Path ).OpenAsync( Page, TestContext.Current.CancellationToken ) );

        Assert.Equal( ["--user", "--scope", "--quiet", "--collect", "--", helper.Path, Page], File.ReadAllLines( systemdRun.Path + ".args" ) );
        Assert.Equal( ["1", Page], File.ReadAllLines( helper.Path + ".args" ) );
    }

    /// <summary>systemd-run expands <c>$VAR</c> in its command, so each <c>$</c> of the helper and the URI reaches it doubled, which it reads as one.</summary>
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AScopedHelpersDollarSignsAreDoubledForSystemdRun( )
    {
        using var systemdRun = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\n", "systemd-run" );
        const string uri = "file:///tmp/captures$$/HOME";

        Assert.Null( await new DesktopHelper( "/opt/x$y/xdg-open", systemdRun.Path ).OpenAsync( uri, TestContext.Current.CancellationToken ) );

        Assert.Equal( ["/opt/x$$y/xdg-open", "file:///tmp/captures$$$$/HOME"], File.ReadAllLines( systemdRun.Path + ".args" )[^2..] );
    }

    [Theory]
    [InlineData( null, true )]
    [InlineData( "0123", false )]
    [Trait( "Category", "Linux" )]
    public void WithoutAScopeTheHelperStartsInASessionOfItsOwnWhenSetsidIsThere( string? invocation, bool session )
    {
        using var systemdRun = new StandInTool( SystemdRun, "systemd-run" );
        using var setsid = new StandInTool( "exit 0\n", "setsid" );
        var variables = new Dictionary<string, string?> { ["INVOCATION_ID"] = invocation, ["PATH"] = systemdRun.Folder + ":" + setsid.Folder };

        var helper = DesktopHelper.For( "xdg-open", name => variables.GetValueOrDefault( name ) );

        Assert.Equal( new DesktopHelper( "xdg-open", session ? null : systemdRun.Path, session ? setsid.Path : null ), helper );
    }

    /// <summary>
    /// The helper runs in a session of its own, so Ctrl+C in the daemon's terminal, or closing it, cannot end an editor it opened. The real
    /// <c>setsid</c> is used where the system has it.
    /// </summary>
    [Fact]
    public async Task AHelperInASessionOfItsOwnIsOutsideTheDaemonsSession( )
    {
        var setsid = DesktopHelper.For( "unused", Environment.GetEnvironmentVariable ).Session;
        Assert.SkipWhen( setsid is null, "This system has no setsid." );
        using var helper = new StandInTool( "printf '%s\\n' \"$1\" > \"$0.args\"\ncut -d' ' -f6 /proc/$$/stat > \"$0.session\"\n" );

        Assert.Null( await new DesktopHelper( helper.Path, Session: setsid ).OpenAsync( Page, TestContext.Current.CancellationToken ) );

        Assert.Equal( [Page], File.ReadAllLines( helper.Path + ".args" ) );
        var own = File.ReadAllText( "/proc/self/stat" ).Split( ' ' )[5];
        Assert.NotEqual( own, File.ReadAllText( helper.Path + ".session" ).Trim( ) );
    }

    /// <summary>The helper and what it opens read the end of their input at once: this process's own input may be a terminal.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AHelperNeverSharesThisProcessesInput( )
    {
        using var helper = new StandInTool( "readlink /proc/self/fd/0 > \"$0.input\"\ncat >> \"$0.input\"\n" );

        Assert.Null( await new DesktopHelper( helper.Path ).OpenAsync( Page, TestContext.Current.CancellationToken, TimeSpan.FromSeconds( 30 ) ) );

        var input = Assert.Single( File.ReadAllLines( helper.Path + ".input" ) );
        Assert.StartsWith( "pipe:", input );
        Assert.NotEqual( new FileInfo( "/proc/self/fd/0" ).LinkTarget, input );
    }

    /// <summary>A helper still running after its start, such as an editor that does not fork, is opened, and never killed.</summary>
    [Fact( Timeout = 10_000 )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AHelperStillRunningAfterItsStartIsLeftRunning( )
    {
        using var helper = new StandInTool( "echo $$ > \"$0.pid\"\nexec sleep 30\n" );

        Assert.Null( await new DesktopHelper( helper.Path ).OpenAsync( Page, TestContext.Current.CancellationToken, TimeSpan.FromMilliseconds( 200 ) ) );

        Assert.True( SpinWait.SpinUntil( ( ) => File.Exists( helper.Path + ".pid" ), TimeSpan.FromSeconds( 2 ) ) );
        using var editor = Process.GetProcessById( int.Parse( File.ReadAllText( helper.Path + ".pid" ).Trim( ), CultureInfo.InvariantCulture ) );
        try
        {
            Assert.False( editor.WaitForExit( TimeSpan.FromMilliseconds( 300 ) ) );
        }
        finally
        {
            editor.Kill( );
        }
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AHelperThatFailsSaysHowItExited( )
    {
        using var helper = new StandInTool( "exit 4\n" );

        var failure = await new DesktopHelper( helper.Path ).OpenAsync( Page, TestContext.Current.CancellationToken );

        Assert.Equal( "exit 4", failure?.Format( UiText.English ) );
    }
}
