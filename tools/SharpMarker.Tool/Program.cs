using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Tool;

internal static class Program
{
    internal static async Task<int> Main( string[] args )
    {
        try
        {
            if ( args is [] or [LocalNames.Help or LocalNames.H] )
            {
                Console.WriteLine( CliCommands.Help );

                return 0;
            }

            if ( args is [LocalNames.Version] )
            {
                Console.WriteLine( "smtool " + ToolRevision.Version );

                return 0;
            }

            if ( args is [var command, LocalNames.Help or LocalNames.H] )
            {
                Console.WriteLine( CliCommands.CommandHelp( command ) );

                return 0;
            }

            if ( args.Length < 2 )
            {
                throw new ArgumentException( "A command and subcommand are required.\n" + CliCommands.CommandHelp( args[0] ) );
            }

            var invocation = CliCommands.Parse( args[0], args[1] );
            if ( args is [_, _, LocalNames.Help or LocalNames.H] )
            {
                Console.WriteLine( CliCommands.Usage( invocation ) );

                return 0;
            }

            return await Dispatch( invocation, CliCommands.Options( invocation, args[2..] ) )
                .ConfigureAwait( false );
        }
        catch ( ArgumentException error )
        {
            Console.Error.WriteLine( "smtool: " + error.Message );

            return 2;
        }
        catch ( OperationCanceledException error )
        {
            Console.Error.WriteLine( "smtool: " + error.Message );

            return SignalBudget.InterruptedExitCode;
        }
        catch ( HarnessCleanupException error )
        {
            // The original failure and the failed cleanup are both in the message; an interrupted run keeps its signal status.
            Console.Error.WriteLine( "smtool: " + error.Message );

            return error.Original is OperationCanceledException ? SignalBudget.InterruptedExitCode : 1;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( "smtool: " + error.Message );

            return 1;
        }
    }

    private static Task<int> Dispatch( ToolInvocation invocation, CommandArguments options ) => invocation.Command switch
    {
        ToolCommand.Release => Task.FromResult( Release( invocation.Operation, options ) ),
        ToolCommand.MacPreview => MacPreview( invocation.Operation, options ),
        ToolCommand.Daemon => Daemon( invocation.Operation, options ),
        ToolCommand.Validate => Validate( invocation.Operation, options ),
        ToolCommand.Helpers => BuildHelpers( options ),
        ToolCommand.Demo => DemoInput( options ),
        ToolCommand.Measure => MeasurementCampaign.Run( options ),
        ToolCommand.OwnerChecks => OwnerChecks.Run( invocation.Operation, options, typeof( Program ).Assembly.Location ),
        ToolCommand.I18n => Task.FromResult( I18nCommands.Inventory( options ) ),
        ToolCommand.Fonts => Task.FromResult( I18nCommands.Subset( options ) ),
        ToolCommand.Vendor => Vendor( options ),
        ToolCommand.Docs => Task.FromResult( DecisionIndex.Run( options ) ),
        ToolCommand.Package => PackageCommands.Run( invocation.Operation, options ),
        _ => throw new ArgumentOutOfRangeException( nameof( invocation ) )
    };

    private static Task<int> MacPreview( ToolOperation operation, CommandArguments options ) => operation switch
    {
        ToolOperation.Build => MacPreviewBundle.Build( options.Require( ToolingTokens.CliOptions.Root ),
            options.Require( ToolingTokens.CliOptions.Output ), options.Optional( ToolingTokens.CliOptions.Dotnet ) ?? "dotnet", MacSigning.From( options ) ),
        ToolOperation.Startup => MacPreviewStartupCheck.Run( options.Require( ToolingTokens.CliOptions.App ),
            options.Require( ToolingTokens.CliOptions.Output ), options.Optional( ToolingTokens.CliOptions.Runs ) ),
        ToolOperation.Smoke => MacPreviewSmokeCheck.Run( options.Require( ToolingTokens.CliOptions.App ),
            options.Require( ToolingTokens.CliOptions.Output ), options.Has( ToolingTokens.CliOptions.WithScreen ) ),
        ToolOperation.Launch => MacPreviewLaunchCheck.Run( options.Require( ToolingTokens.CliOptions.App ),
            options.Require( ToolingTokens.CliOptions.Output ) ),
        _ => throw new ArgumentOutOfRangeException( nameof( operation ) )
    };

    private static async Task<int> DemoInput( CommandArguments options )
    {
        using var budget = new SignalBudget( TimeSpan.FromMinutes( 2 ) );
        var receipt = await InputReleaseProof
            .Run( options.Optional( ToolingTokens.CliOptions.Root ) ?? Environment.CurrentDirectory, options.Require( ToolingTokens.CliOptions.Output ),
                options.Optional( ToolingTokens.CliOptions.Aquamarine ), budget.Token )
            .ConfigureAwait( false );

        Console.WriteLine( receipt.ToJsonString( new JsonSerializerOptions { WriteIndented = true } ) );

        return 0;
    }

    private static int Release( ToolOperation mode, CommandArguments options )
    {
        var root = options.Require( ToolingTokens.CliOptions.Root );
        switch ( mode )
        {
            case ToolOperation.Record:
                ReleaseBundle.Record( root );

                return 0;
            case ToolOperation.Verify:
                return ReleaseBundle.Verify( root ) ? 0 : 1;
            case ToolOperation.Integration:
                ReleaseBundle.Integration( root, options.Require( LocalNames.Launcher ) );

                return 0;
        }

        throw new ArgumentException( "Unknown release command: " + mode );
    }

    private static async Task<int> Daemon( ToolOperation mode, CommandArguments options )
    {
        var releases = options.Require( LocalNames.ReleaseRoot );
        if ( mode == ToolOperation.InUse )
        {
            foreach ( var release in new ProcReader( ).FindReleasesInUse( releases ) )
            {
                Console.WriteLine( release );
            }

            return 0;
        }

        if ( mode is ToolOperation.Restart or ToolOperation.Stop )
        {
            return await new DaemonLifecycle( )
                .Restart( releases, options.Require( LocalNames.Launcher ), stopOnly: mode == ToolOperation.Stop )
                .ConfigureAwait( false );
        }

        throw new ArgumentException( "Unknown daemon command: " + mode );
    }

    /// <summary>Copies Tessera from its checkout into vendor/, or with --check compares the copy with the checkout.</summary>
    private static Task<int> Vendor( CommandArguments options )
    {
        var root = options.Optional( ToolingTokens.CliOptions.Root ) ?? Environment.CurrentDirectory;

        return VendorSync.Tessera( options.Require( LocalNames.From ), root, options.Has( I18nOptions.Check ) );
    }

    private static async Task<int> Validate( ToolOperation mode, CommandArguments options )
    {
        if ( mode is ToolOperation.Phase5 or ToolOperation.Memory )
        {
            return await ValidateGate( mode, options )
                .ConfigureAwait( false );
        }

        var root = options.Optional( ToolingTokens.CliOptions.Root ) ?? Environment.CurrentDirectory;
        var dotnet = options.Optional( ToolingTokens.CliOptions.Dotnet ) ?? ToolProcess.Dotnet;
        switch ( mode )
        {
            case ToolOperation.Readability:
                var shardOption = options.Optional( ToolingTokens.CliOptions.Shard );
                ReadabilityShard? shard = null;
                if ( shardOption is not null )
                {
                    shard = ReadabilityShard.Parse( shardOption );
                }

                await ReadabilityValidation
                    .Run( root, dotnet, shard: shard )
                    .ConfigureAwait( false );

                return 0;
            case ToolOperation.Diagnostics:
                await CiValidation
                    .Diagnostics( root, dotnet, options.Optional( ToolingTokens.CliOptions.Ordinary ), options.Optional( LocalNames.Diagnostics ) )
                    .ConfigureAwait( false );

                Console.WriteLine( "PASS diagnostics property origin and supplied Native AOT channel probes" );

                return 0;
            case ToolOperation.NativeCli:
                await CiValidation
                    .NativeCli( root, options.Require( LocalNames.Binary ) )
                    .ConfigureAwait( false );

                Console.WriteLine( "15 CLI cases passed" );

                return 0;
        }

        throw new ArgumentException( "Unknown validator: " + mode );
    }

    private static async Task<int> ValidateGate( ToolOperation mode, CommandArguments options )
    {
        var input = JsonNode.Parse( await File
                        .ReadAllTextAsync( options.Require( LocalNames.Input ) )
                        .ConfigureAwait( false ) ) as JsonArray ??
                    throw new InvalidDataException( "Gate input must be an array of recorded measurements." );

        var receipt = mode switch
        {
            ToolOperation.Phase5 => MeasurementGates.Phase5( input ),
            ToolOperation.Memory => MeasurementGates.Memory( input ),
            _ => throw new ArgumentOutOfRangeException( nameof( mode ) )
        };

        var json = receipt.ToJsonString( new JsonSerializerOptions { WriteIndented = true } ) + "\n";
        if ( options.Optional( ToolingTokens.CliOptions.Output ) is { } output )
        {
            await File
                .WriteAllTextAsync( output, json )
                .ConfigureAwait( false );
        }

        Console.Write( json );

        return receipt[ToolingTokens.PropertyNames.Passed]!.GetValue<bool>( ) ? 0 : 1;
    }

    private static async Task<int> BuildHelpers( CommandArguments options )
    {
        var root = options.Optional( ToolingTokens.CliOptions.Root ) ?? Environment.CurrentDirectory;
        var output = options.Require( ToolingTokens.CliOptions.Output );
        var kinds = HelperBuilder.Select( options.Optional( LocalNames.Kind ) );
        foreach ( var kind in kinds )
        {
            var destination = kinds.Count > 1 ? Path.Combine( output, CliCommands.Name( kind ) ) : output;
            Console.WriteLine( await HelperBuilder
                .Build( root, destination, kind )
                .ConfigureAwait( false ) );
        }

        return 0;
    }
}

file static class LocalNames
{
    internal const string Binary = "--binary";

    internal const string Diagnostics = "--diagnostics";

    internal const string From = "--from";

    internal const string H = "-h";

    internal const string Help = "--help";

    internal const string Input = "--input";

    internal const string Kind = "--kind";

    internal const string Launcher = "--launcher";

    internal const string ReleaseRoot = "--release-root";

    internal const string Version = "--version";
}
