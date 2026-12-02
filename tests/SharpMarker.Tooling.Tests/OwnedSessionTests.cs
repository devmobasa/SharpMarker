using System.Diagnostics;
using System.Globalization;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class OwnedSessionTests
{
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public async Task ParentCleanupFindsNestedScopesWhileChildCleanupLeavesItsParentAndSiblingAlone( )
    {
        using var work = new Workspace( );
        var parent = new OwnedSessions( work.Write( "parent-registry", "" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var nested = new OwnedSessions( work.Write( "nested-registry", "" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var environment = new Dictionary<string, string>
        {
            ["PATH"] = "/usr/bin:/bin",
            [OwnedSessions.TokenVariable] = parent.Token,
            [OwnedSessions.RegistryVariable] = parent.Registry
        };

        using var sibling = parent.Start( "/bin/sleep", ["30"], work.Root, environment );
        using var child = nested.Start( "/bin/sleep", ["30"], work.Root, environment );
        try
        {
            Assert.True( sibling.StartInfo.KillOnParentExit );
            Assert.True( child.StartInfo.KillOnParentExit );

            var groups = OwnedSessions.EligibleGroups( parent.Registry, parent.Token );
            Assert.Contains( sibling.Id, groups );
            Assert.Contains( child.Id, groups );
            nested.Kill( );
            await child
                .WaitForExitAsync( TestContext.Current.CancellationToken )
                .WaitAsync( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken );

            Assert.False( sibling.HasExited );
        }
        finally
        {
            parent.Kill( );
            nested.Kill( );
        }
    }

    [Fact]
    public void EmptyTokenRefusesBeforeOpeningTheRegistryAndReusedPidDoesNotAuthorizeCleanup( )
    {
        Assert.Throws<ArgumentException>( ( ) => OwnedSessions.EligibleGroups( "/absent", "" ) );
        Assert.Throws<ArgumentException>( ( ) => OwnedSessions.EligibleGroups( "/absent", "   " ) );
        using var work = new Workspace( );
        var registry = work.Write( "registry", "{\"pid\":101,\"group\":101,\"session\":101,\"started\":\"old\"}\n" );
        ProcEntry( work, 101, 101, 101, "unrelated" );
        ProcEntry( work, 102, 102, 102, "this-run" );
        ProcEntry( work, 103, 200, 200, "this-run" );
        ProcEntry( work, 104, 200, 200, "unrelated" );
        var groups = OwnedSessions.EligibleGroups( registry, "this-run", new ProcReader( Path.Combine( work.Root, "proc" ) ) );

        Assert.Equal( new[] { 102 }, groups );
    }

    [Fact]
    public void AGroupWithAMemberInsideExecIsUnsettledUntilThatMembersEnvironmentReads( )
    {
        using var work = new Workspace( );
        var registry = work.Write( "registry", "" );
        ProcEntry( work, 301, 301, 301, "this-run" );
        ProcEntry( work, 302, 301, 301, "this-run" );
        ProcEntry( work, 401, 401, 401, "this-run" );
        ProcEntry( work, 402, 401, 401, "unrelated" );
        ProcEntry( work, 403, 401, 401, "this-run" );
        ProcEntry( work, 501, 501, 501, "this-run" );
        foreach ( var pid in new[] { 302, 403, 501 } )
        {
            File.WriteAllBytes( Path.Combine( work.Root, $"proc/{pid}/environ" ), [] );
        }

        var proc = new ProcReader( Path.Combine( work.Root, "proc" ) );
        var (eligible, unsettled) = OwnedSessions.Scan( registry, "this-run", proc );
        Assert.Empty( eligible );
        Assert.Equal( [301], unsettled );

        File.WriteAllText( Path.Combine( work.Root, "proc/302/environ" ), OwnedSessions.TokenVariable + "=this-run\0" );
        (eligible, unsettled) = OwnedSessions.Scan( registry, "this-run", proc );
        Assert.Equal( [301], eligible );
        Assert.Empty( unsettled );
    }

    [Theory]
    [InlineData( 301, false, true )]
    [InlineData( 401, false, false )]
    [InlineData( 501, false, false )]
    [InlineData( 601, true, false )]
    [InlineData( 701, false, false )]
    public void ATargetedGroupScanKeepsTheTokenAndExecGuards( int group, bool eligible, bool unsettled )
    {
        using var work = new Workspace( );
        var registry = work.Write( "registry", "" );
        ProcEntry( work, 301, 301, 301, "this-run" );
        ProcEntry( work, 302, 301, 301, "this-run" );
        ProcEntry( work, 401, 401, 401, "this-run" );
        ProcEntry( work, 402, 401, 401, "unrelated" );
        ProcEntry( work, 501, 501, 501, "this-run" );
        ProcEntry( work, 601, 601, 601, "this-run" );
        foreach ( var pid in new[] { 302, 501 } )
        {
            File.WriteAllBytes( Path.Combine( work.Root, $"proc/{pid}/environ" ), [] );
        }

        var proc = new ProcReader( Path.Combine( work.Root, "proc" ) );
        var result = OwnedSessions.Scan( registry, "this-run", proc, targetGroup: group );
        Assert.Equal( eligible ? new[] { group } : [], result.Eligible );
        Assert.Equal( unsettled ? new[] { group } : [], result.Unsettled );
    }

    [Fact]
    public void RawTokenSurvivesInvalidUtf8ElsewhereButTheOwnerGroupIsNeverEligible( )
    {
        using var work = new Workspace( );
        var registry = work.Write( "registry", "" );
        ProcEntry( work, 101, 101, 101, "this-run" );
        File.WriteAllBytes( Path.Combine( work.Root, "proc/101/environ" ),
            [255, 0, .. System.Text.Encoding.UTF8.GetBytes( OwnedSessions.TokenVariable + "=this-run\0" )] );

        var ownerGroup = new ProcReader( ).Identity( Environment.ProcessId )!.Group;
        ProcEntry( work, 102, ownerGroup, ownerGroup, "this-run" );

        Assert.Equal( new[] { 101 }, OwnedSessions.EligibleGroups( registry, "this-run", new ProcReader( Path.Combine( work.Root, "proc" ) ) ) );
    }

    [Fact]
    public async Task TokenCleanupFindsDetachedClipboardSessionsButLeavesUnrelatedProcessesAlive( )
    {
        using var work = new Workspace( );
        var registry = work.Write( "registry", "" );
        var sessions = new OwnedSessions( registry, Guid
            .NewGuid( )
            .ToString( "N" ) );

        var unrelatedInfo = new ProcessStartInfo( "/usr/bin/setsid" ) { UseShellExecute = false };
        unrelatedInfo.ArgumentList.Add( "/bin/sleep" );
        unrelatedInfo.ArgumentList.Add( "30" );
        using var unrelated = Process.Start( unrelatedInfo )!;
        try
        {
            using var wrapper = sessions.Start( "/bin/sh", ["-c", "setsid /bin/sleep 30 </dev/null >/dev/null 2>&1 & echo $!"], work.Root,
                new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" } );

            var orphan = int.Parse( (await wrapper.StandardOutput.ReadLineAsync( TestContext.Current.CancellationToken ))!, CultureInfo.InvariantCulture );
            await wrapper.WaitForExitAsync( TestContext.Current.CancellationToken );
            var proc = new ProcReader( );

            // $! names the child before it calls setsid() and execs sleep. While sleep is exec'd the kernel shows its environment as
            // empty or refuses to read it, so wait for sleep to run in its own session and check the token in that same read.
            var environment = await Settled( proc, orphan );
            Assert.NotNull( environment );
            Assert.Equal( sessions.Token, environment[OwnedSessions.TokenVariable] );
            Assert.Equal( orphan, proc.Identity( orphan )!.Group );
            sessions.Kill( );
            var deadline = Stopwatch.StartNew( );
            while ( proc.Identity( orphan ) is { State: not ('Z' or 'X') } && deadline.Elapsed < TimeSpan.FromSeconds( 2 ) )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.True( proc.Identity( orphan ) is null or { State: 'Z' or 'X' } );
            Assert.False( unrelated.HasExited );
        }
        finally
        {
            sessions.Kill( );
            if ( !unrelated.HasExited )
            {
                unrelated.Kill( entireProcessTree: true );
            }

            await unrelated.WaitForExitAsync( TestContext.Current.CancellationToken );
        }
    }

    [Fact]
    public async Task ASharedSessionKeepsWhatACleanCommandStartedUntilItsOwnerKillsItButStillKillsATimedOutCommand( )
    {
        using var work = new Workspace( );
        var shared = new OwnedSessions( work.Write( "registry", "" ), Guid
            .NewGuid( )
            .ToString( "N" ) );

        var proc = new ProcReader( );
        try
        {
            var clean = await ToolProcess.Run( "/bin/sh", ["-c", "setsid /bin/sleep 30 </dev/null >/dev/null 2>&1 & echo $!"],
                cancellation: TestContext.Current.CancellationToken, shared: shared );

            var server = int.Parse( clean.Output.Trim( ), CultureInfo.InvariantCulture );
            Assert.NotNull( await Settled( proc, server ) );
            shared.Kill( );
            Assert.True( await Gone( proc, server ) );

            var marker = Path.Combine( work.Root, "detached" );
            await Assert.ThrowsAsync<TimeoutException>( ( ) => ToolProcess.Run( "/bin/sh",
                ["-c", $"setsid /bin/sleep 30 </dev/null >/dev/null 2>&1 & echo $! > '{marker}'; exec /bin/sleep 30"],
                timeout: TimeSpan.FromMilliseconds( 500 ), cancellation: TestContext.Current.CancellationToken, shared: shared ) );

            Assert.True( await Gone( proc, int.Parse( File
                .ReadAllText( marker )
                .Trim( ), CultureInfo.InvariantCulture ) ) );
        }
        finally
        {
            shared.Kill( );
        }
    }

    private static async Task<Dictionary<string, string>?> Settled( ProcReader proc, int pid )
    {
        var started = Stopwatch.StartNew( );
        var environment = SettledSleep( proc, pid );
        while ( environment is null && started.Elapsed < TimeSpan.FromSeconds( 5 ) )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
            environment = SettledSleep( proc, pid );
        }

        return environment;
    }

    private static async Task<bool> Gone( ProcReader proc, int pid )
    {
        var started = Stopwatch.StartNew( );
        while ( proc.Identity( pid ) is { State: not ('Z' or 'X') } && started.Elapsed < TimeSpan.FromSeconds( 2 ) )
        {
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        return proc.Identity( pid ) is null or { State: 'Z' or 'X' };
    }

    /// <summary>The environment of a sleep that leads its own session once its exec has finished; null until then.</summary>
    private static Dictionary<string, string>? SettledSleep( ProcReader proc, int pid )
    {
        try
        {
            if ( proc.Identity( pid )
                     ?.Group !=
                 pid ||
                 File
                     .ReadAllText( proc.Entry( pid, "comm" ) )
                     .Trim( ) !=
                 "sleep" )
            {
                return null;
            }

            var environment = proc.Environment( pid );

            return environment.Count == 0 ? null : environment;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    private static void ProcEntry( Workspace work, int pid, int group, int session, string token )
    {
        var path = Path.Combine( work.Root, "proc", pid.ToString( CultureInfo.InvariantCulture ) );
        Directory.CreateDirectory( path );
        File.WriteAllText( Path.Combine( path, "stat" ),
            $"{pid} (name with ) parentheses) S 1 {group} {session} " + string.Join( ' ', Enumerable.Repeat( "0", 15 ) ) + " new 0\n" );

        File.WriteAllText( Path.Combine( path, "environ" ), OwnedSessions.TokenVariable + "=" + token + "\0" );
    }
}
