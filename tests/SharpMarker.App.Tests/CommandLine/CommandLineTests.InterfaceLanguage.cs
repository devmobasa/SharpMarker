using System.Collections.Concurrent;
using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    internal string? InterfaceLanguage { get; set; }

    [Fact]
    public async Task ACommandProcessOverrideCannotReplaceTheRunningOwnersLanguageOrSavedChoice( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"ui":{"language":"auto"}}""" );
        var authored = File.ReadAllBytes( _paths.Config );
        using var holder = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        var requests = new ConcurrentQueue<RemoteCommandRequest>( );
        RegisterRemoteRequests( holder!, requests );
        var owner = Scenario.Start( );
        owner.App.ApplyConfiguration( owner.App.State.Config, PseudoLocale.Text );
        InterfaceLanguage = UiLanguageNames.English;
        var result = await Run( "--daemon-action=undo" );
        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        var request = Assert.Single( requests );
        Assert.Equal( RemoteRequestKind.Command, request.Kind );
        Assert.Equal( "undo", request.Command );
        owner.Command( request.Command! );
        Assert.Same( PseudoLocale.Text, owner.App.UiText );
        Assert.StartsWith( "[!!", owner.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( authored, File.ReadAllBytes( _paths.Config ) );
    }
}
