using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class PreparedOwnerTests
{
    [Fact]
    public async Task ViewOnlyRunsTheMeasurementWorkerWithoutLaunchingManualChecks( )
    {
        using var fixture = new PreparedOwnerFixture( );
        var revision = await fixture.Initialize( );
        var binaries = fixture.Binaries( revision );
        using var work = new Workspace( );
        var workerArguments = Path.Combine( work.Root, "worker-arguments" );

        // Only the process boundary is a stand-in; this test does not claim any measurement passed.
        var sdk = work.Write( "dotnet", "#!/bin/sh\nprintf '%s\\n' \"$@\" > '" + workerArguments + "'\nexit 0\n" );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( sdk, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        using var processes = new HarnessProcesses( work.Root, work.Root );
        var child = processes.Spawn( [
            ToolProcess.Dotnet,
            Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ), "owner-checks", "run",
            "--run-on-desktop", "--view-only", "--monitor", "DP-1", "--root", fixture.Source, "--output", fixture.Output,
            "--dotnet", sdk, "--app", binaries.App, "--probe", binaries.Probe, "--pointer", binaries.Pointer,
            "--ordinary", binaries.Ordinary, "--companion", binaries.Companion
        ], "owner", new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, input: true );

        await child.StandardInput.WriteLineAsync( );
        child.StandardInput.Close( );
        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 15 ), TestContext.Current.CancellationToken );

        var log = File.ReadAllText( processes.TracePath( "owner" ) );
        Assert.True( child.ExitCode == 0, log );
        Assert.Contains( "Finished view-only campaign", log );
        var arguments = File.ReadAllLines( workerArguments );
        Assert.Equal( new[] { "measure", "physical", "--run-on-desktop", "--resume" }, arguments[1..5] );
        Assert.Contains( Path.Combine( fixture.Output, "finished-toolbar" ), arguments );
        Assert.Contains( "--finished-toolbar", arguments );
        Assert.False( File.Exists( fixture.UnexpectedExecution ) );
        Assert.False( File.Exists( Path.Combine( fixture.Output, "owner-checks.json" ) ) );
    }

    [Fact]
    public async Task TheManualStageWarnsThatRealClipboardContentsWillChange( )
    {
        using var fixture = new PreparedOwnerFixture( );
        var revision = await fixture.Initialize( );
        var binaries = fixture.Binaries( revision );
        using var work = new Workspace( );

        // The measurement worker is a stand-in; the manual stage then stops at the missing compositor before any connection.
        var sdk = work.Write( "dotnet", "#!/bin/sh\nexit 0\n" );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( sdk, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        using var processes = new HarnessProcesses( work.Root, work.Root );
        var child = processes.Spawn( [
            ToolProcess.Dotnet,
            Path.Combine( Workspace.Repository, "tools/SharpMarker.Tool/bin/Release/net11.0/smtool.dll" ), "owner-checks", "run",
            "--run-on-desktop", "--monitor", "DP-1", "--root", fixture.Source, "--output", fixture.Output,
            "--dotnet", sdk, "--app", binaries.App, "--probe", binaries.Probe, "--pointer", binaries.Pointer,
            "--ordinary", binaries.Ordinary, "--companion", binaries.Companion
        ], "owner", new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, input: true );

        await child.StandardInput.WriteLineAsync( );
        child.StandardInput.Close( );
        await child
            .WaitForExitAsync( TestContext.Current.CancellationToken )
            .WaitAsync( TimeSpan.FromSeconds( 15 ), TestContext.Current.CancellationToken );

        var log = File.ReadAllText( processes.TracePath( "owner" ) );
        Assert.True( child.ExitCode == 2, log );
        var warning = log.IndexOf( OwnerChecks.ManualStageWarning, StringComparison.Ordinal );
        Assert.True( warning >= 0, log );
        Assert.True( warning < log.IndexOf( "Run this from the owner's Hyprland Wayland session.", StringComparison.Ordinal ), log );
        Assert.Contains( "real clipboard contents will change", OwnerChecks.ManualStageWarning );
        Assert.False( File.Exists( fixture.UnexpectedExecution ) );
        Assert.False( File.Exists( Path.Combine( fixture.Output, "owner-checks.json" ) ) );
    }

    [Fact]
    public async Task OwnerAndMeasureCommandsRefuseACheckoutAtAnotherRevisionThanSmtool( )
    {
        using var fixture = new PreparedOwnerFixture( );
        await fixture.Initialize( );
        await fixture.Advance( );

        var owner = await ToolCliTests.Run( "owner-checks", "prepare", "--root", fixture.Source, "--output", fixture.Output );
        var measure = await ToolCliTests.Run( "measure", "physical", "--prepare-only", "--root", fixture.Source, "--output",
            fixture.Output );

        Assert.Equal( 2, owner.ExitCode );
        Assert.Contains( "smtool was built from " + ToolRevision.Current, owner.Error );
        Assert.Equal( 2, measure.ExitCode );
        Assert.Contains( "smtool was built from " + ToolRevision.Current, measure.Error );
        Assert.False( Directory.Exists( fixture.Output ) );
    }

    [Fact]
    public async Task ADirtyCheckoutIsRefusedAndReceiptsRecordSmtoolsRevision( )
    {
        using var fixture = new PreparedOwnerFixture( );
        var revision = await fixture.Initialize( );
        var binaries = fixture.Binaries( revision );
        var untracked = Path.Combine( fixture.Source, "uncommitted.txt" );
        File.WriteAllText( untracked, "dirty" );
        var dirty = await ToolCliTests.Run( "owner-checks", "prepare", "--root", fixture.Source, "--output", fixture.Output );
        Assert.Equal( 2, dirty.ExitCode );
        Assert.Contains( "clean committed checkout", dirty.Error );
        Assert.False( Directory.Exists( fixture.Output ) );
        File.Delete( untracked );

        var prepared = await ToolCliTests.Run( "owner-checks", "prepare", "--root", fixture.Source, "--output", fixture.Output,
            "--dotnet", "/a-sdk-that-must-not-be-used", "--app", binaries.App, "--probe", binaries.Probe,
            "--pointer", binaries.Pointer, "--ordinary", binaries.Ordinary, "--companion", binaries.Companion );

        Assert.True( prepared.ExitCode == 0, prepared.Output + prepared.Error );
        var preparation = JsonNode.Parse( File.ReadAllText( Path.Combine( fixture.Output, "preparation.json" ) ) )!;
        var build = JsonNode.Parse( File.ReadAllText( Path.Combine( fixture.Output, "finished-toolbar/build.json" ) ) )!;
        Assert.Equal( ToolRevision.Current, preparation["smtool_revision"]!.GetValue<string>( ) );
        Assert.Equal( ToolRevision.Current, build["smtool_revision"]!.GetValue<string>( ) );
        Assert.Equal( revision, ToolRevision.Current );
    }

    [Fact]
    public async Task ManualResumePreservesEvidenceAndRefusesAChangedPreparedBinary( )
    {
        using var fixture = new PreparedOwnerFixture( );
        var revision = await fixture.Initialize( );
        var binaries = fixture.Binaries( revision );
        var prepared = await ToolCliTests.Run( "owner-checks", "prepare", "--root", fixture.Source, "--output", fixture.Output,
            "--dotnet", "/a-sdk-that-must-not-be-used", "--app", binaries.App, "--probe", binaries.Probe,
            "--pointer", binaries.Pointer, "--ordinary", binaries.Ordinary, "--companion", binaries.Companion );

        Assert.Equal( 0, prepared.ExitCode );
        var gate = Path.Combine( fixture.Output, "finished-toolbar" );
        var metadata = JsonNode.Parse( File.ReadAllText( Path.Combine( gate, "build.json" ) ) )!.AsObject( );
        var sequence = CampaignReceipts.Modes( 10 );
        var runs = new JsonArray( );
        foreach ( var count in new[] { 200, 10000 } )
        {
            for ( var index = 0; index < sequence.Count; index++ )
            {
                var run = CampaignResumeTests.Run( metadata );
                run["shapes"] = count;
                run["fractional"] = sequence[index] == "fractional";
                var folder = Path.Combine( gate, $"shapes-{count}-{index + 1:00}-{sequence[index]}" );
                Directory.CreateDirectory( folder );
                File.WriteAllText( Path.Combine( folder, "results.json" ), run.ToJsonString( ) );
                run["mode"] = sequence[index];
                runs.Add( run );
            }
        }

        var indexPath = Path.Combine( gate, "runs.json" );
        File.WriteAllText( indexPath, runs.ToJsonString( ) );
        var before = File.ReadAllBytes( indexPath );
        var failedResume = Path.Combine( fixture.Output, "manual-resume.json" );
        File.WriteAllText( failedResume, "{\"repeated_measurements\":false,\"attempt\":\"failed before any owner answer\"}" );
        var originalEvent = File.ReadAllBytes( failedResume );
        await OwnerChecks.ValidateManualResume( fixture.Output, "DP-1", TestContext.Current.CancellationToken );
        Assert.Equal( before, File.ReadAllBytes( indexPath ) );
        Assert.Equal( originalEvent, File.ReadAllBytes( failedResume ) );
        File.AppendAllText( Path.Combine( fixture.Output, "ordinary/SharpMarker.App" ), "# changed\n" );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => OwnerChecks.ValidateManualResume( fixture.Output, "DP-1", TestContext.Current.CancellationToken ) );
        Assert.False( File.Exists( fixture.UnexpectedExecution ) );
        Assert.False( File.Exists( Path.Combine( fixture.Output, "owner-checks.json" ) ) );
    }

    [Fact]
    public async Task PreparationCopiesPinnedBinariesWithoutConnectingOrSendingInput( )
    {
        using var fixture = new PreparedOwnerFixture( );
        var revision = await fixture.Initialize( );
        var binaries = fixture.Binaries( revision );
        var result = await ToolCliTests.Run( "owner-checks", "prepare", "--root", fixture.Source, "--output", fixture.Output,
            "--dotnet", "/a-sdk-that-must-not-be-used", "--app", binaries.App, "--probe", binaries.Probe,
            "--pointer", binaries.Pointer, "--ordinary", binaries.Ordinary, "--companion", binaries.Companion );

        Assert.Equal( 0, result.ExitCode );
        Assert.False( File.Exists( fixture.UnexpectedExecution ) );
        var receipt = JsonNode.Parse( File.ReadAllText( Path.Combine( fixture.Output, "preparation.json" ) ) )!;
        Assert.False( receipt["desktop_input"]!.GetValue<bool>( ) );
        Assert.False( receipt["installed"]!.GetValue<bool>( ) );
        Assert.Equal( revision, receipt["ordinary_binary"]!["binary_source_commit"]!.GetValue<string>( ) );
        Assert.Equal( File.ReadAllBytes( binaries.App ), File.ReadAllBytes( Path.Combine( fixture.Output, "finished-toolbar/native/SharpMarker.App" ) ) );
    }
}

internal sealed class PreparedOwnerFixture : IDisposable
{
    private readonly Workspace _work = new( );

    internal string Source => Path.Combine( _work.Root, "source" );

    internal string Output => Path.Combine( _work.Root, "campaign" );

    internal string UnexpectedExecution => Path.Combine( _work.Root, "unexpected-execution" );

    /// <summary>
    /// Owner commands refuse a checkout whose HEAD differs from smtool's embedded revision, so the fixture is a sparse,
    /// shared clone of this repository at that revision. Only the harness inputs are checked out; the stand-in harness
    /// sources are ignored files, so the clone stays clean.
    /// </summary>
    internal async Task<string> Initialize( )
    {
        var revision = ToolRevision.Current ?? throw new InvalidOperationException( "The tooling build has no embedded Git revision." );
        await Git( _work.Root, "clone", "--quiet", "--shared", "--no-checkout", Workspace.Repository,
            Source );

        await Git( Source, "sparse-checkout", "set", "--no-cone", "/tools/vptr.c" );
        await Git( Source, "checkout", "--quiet", "--detach", revision );
        File.AppendAllText( Path.Combine( Source, ".git/info/exclude" ), "/tools/SharpMarker.Tooling/Fixture.cs\n/tools/SharpMarker.Tool/Fixture.cs\n" );
        _work.Write( "source/tools/SharpMarker.Tooling/Fixture.cs", "// portable source\n" );
        _work.Write( "source/tools/SharpMarker.Tool/Fixture.cs", "// portable source\n" );

        return await MeasurementProvenance.Revision( Source, TestContext.Current.CancellationToken );
    }

    /// <summary>A second fixture commit moves HEAD away from smtool's revision.</summary>
    internal Task Advance( ) => Git( Source, "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "commit",
        "--quiet", "--allow-empty", "-m", "later" );

    internal (string App, string Ordinary, string Companion, string Probe, string Pointer) Binaries( string revision )
    {
        var app = Executable( "diagnostic/SharpMarker.App", "Wayscriber 0.1.0+" + revision, diagnostics: true );
        var ordinary = Executable( "ordinary/SharpMarker.App", "Wayscriber 0.1.0+" + revision );
        var companion = Executable( "companion/SharpMarker.Configurator", "0.1.0+" + revision );
        var pointer = Executable( "pointer/vptr", "helper" );
        var probe = _work.Write( "probe/SharpMarker.OverlayProbe.dll", "portable stand-in" );
        _work.Write( "probe/SharpMarker.OverlayProbe.runtimeconfig.json", "{}" );

        return (app, ordinary, companion, probe, pointer);
    }

    private string Executable( string name, string version, bool diagnostics = false )
    {
        var marker = diagnostics ? "# WAYSCRIBER_OWNED_DIAGNOSTICS WAYSCRIBER_CADENCE_TRACE [seed] restored=\n" : "";
        var path = _work.Write( name,
            "#!/bin/sh\n" +
            marker +
            "if [ \"$1\" = '--version' ]; then printf '%s\\n' '" +
            version +
            "'; exit 0; fi\n" +
            "printf unexpected > '" +
            UnexpectedExecution +
            "'; exit 77\n" );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        return path;
    }

    private static async Task Git( string directory, params string[] arguments )
    {
        var result = await ToolProcess.Run( "git", arguments, directory, cancellation: TestContext.Current.CancellationToken );
        Assert.True( result.ExitCode == 0, result.Output + result.Error );
    }

    public void Dispose( ) => _work.Dispose( );
}
