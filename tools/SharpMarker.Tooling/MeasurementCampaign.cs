using System.Collections;
using System.Globalization;
using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

public static class MeasurementCampaign
{
    private static readonly string[] Common = [CliOptions.Root, CliOptions.Dotnet, CliOptions.Output];

    private static readonly string[] Rewrite = [CliOptions.App, CliOptions.Probe, CliOptions.Pointer, CliOptions.Runs, CliOptions.FinishedToolbar];

    /// <summary>Options each mode uses; anything else supplied with that mode is refused instead of ignored.</summary>
    private static string[] Accepted( string mode )
    {
        return mode switch
        {
            CliOptions.PrepareOnly => [.. Common, .. Rewrite],
            CliOptions.RunOnDesktop => [.. Common, .. Rewrite, CliOptions.Monitor, CliOptions.Resume],
            _ => [.. Common, .. Rewrite, CliOptions.Shapes, CliOptions.Scale, CliOptions.Fractional, CliOptions.Aquamarine]
        };
    }

    /// <summary>Exactly one mode, only the options that mode uses, and a monitor for desktop runs.</summary>
    private static void ValidateMode( CommandArguments args )
    {
        var modes = new[] { CliOptions.PrepareOnly, CliOptions.RunOnDesktop, CliOptions.Nested };
        if ( modes.Count( args.Has ) != 1 )
        {
            throw new ArgumentException( "Use exactly one of --prepare-only, --run-on-desktop or --nested." );
        }

        var mode = modes.Single( args.Has );
        var accepted = Accepted( mode );
        var ignored = args
            .Supplied.Where( option => option != mode && !accepted.Contains( option ) )
            .ToArray( );

        if ( ignored.Length > 0 )
        {
            throw new ArgumentException( $"{mode} does not use {string.Join( ", ", ignored )}." );
        }

        if ( mode == CliOptions.RunOnDesktop && string.IsNullOrEmpty( args.Optional( CliOptions.Monitor ) ) )
        {
            throw new ArgumentException( "--run-on-desktop requires --monitor." );
        }

        ValidateResumeOptions( args );
    }

    public static async Task<int> Run( CommandArguments args )
    {
        ValidateMode( args );
        var root = Path.GetFullPath( args.Optional( CliOptions.Root ) ?? Environment.CurrentDirectory );
        var dotnet = args.Optional( CliOptions.Dotnet ) ?? ToolProcess.Dotnet;
        var nested = args.Has( CliOptions.Nested );
        var monitor = nested ? "TEST" : args.Optional( CliOptions.Monitor );
        await MeasurementProvenance
            .RequireToolRevision( root, ToolRevision.Current )
            .ConfigureAwait( false );

        var count = int.Parse( args.Optional( CliOptions.Shapes ) ?? "200", CultureInfo.InvariantCulture );
        var scale = double.Parse( args.Optional( CliOptions.Scale ) ?? "1", CultureInfo.InvariantCulture );
        var sequence = CampaignReceipts.Modes( int.Parse( args.Optional( CliOptions.Runs ) ?? "10", CultureInfo.InvariantCulture ) );
        if ( count is not (200 or 10000) || !double.IsFinite( scale ) || scale <= 0 )
        {
            throw new ArgumentException( "Use --shapes 200 or 10000 and a finite positive --scale." );
        }

        using var budget = new SignalBudget( TimeSpan.FromHours( 2 ) );
        if ( !nested )
        {
            await MeasurementProvenance
                .RequireClean( root, budget.Token )
                .ConfigureAwait( false );
        }

        var revision = await MeasurementProvenance
            .Revision( root, budget.Token )
            .ConfigureAwait( false );

        if ( args.Optional( CliOptions.App ) is { } supplied )
        {
            await MeasurementProvenance
                .BinaryIdentity( supplied, revision, budget.Token )
                .ConfigureAwait( false );

            MeasurementProvenance.RequireMeasurementBinary( supplied );
        }

        var resumed = args.Optional( CliOptions.Resume ) is not null;
        var output = Path.GetFullPath( args.Optional( CliOptions.Resume ) ??
                                       args.Optional( CliOptions.Output ) ??
                                       Path.Combine( root, PathNames.Artifacts,
                                           PathNames.SmtoolPhysical + DateTime.UtcNow.ToString( ValueFormats.YyyyMMddHHmmss, CultureInfo.InvariantCulture ) ) );

        var prepared = resumed
            ? await CampaignResume
                .Load( output, monitor!, sequence, revision, args.Has( CliOptions.FinishedToolbar ), budget.Token )
                .ConfigureAwait( false )
            : await HarnessPreparation
                .Measurement( root, output, dotnet, sequence.Count, args.Has( CliOptions.FinishedToolbar ), args,
                    budget.Token )
                .ConfigureAwait( false );

        if ( args.Has( CliOptions.PrepareOnly ) )
        {
            Console.WriteLine( "Prepared only. No compositor connection, desktop input or installation." );

            return 0;
        }

        var inherited = Environment
            .GetEnvironmentVariables( )
            .Cast<DictionaryEntry>( )
            .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

        if ( nested )
        {
            using var compositor = new NestedCompositor( Path.Combine( output, PathNames.Compositor ), inherited, scale: scale,
                aquamarine: args.Optional( CliOptions.Aquamarine ) );

            await compositor
                .Start( cancellation: budget.Token )
                .ConfigureAwait( false );

            await PhysicalMeasurement
                .Run( new( prepared.Binary, prepared.Pointer, prepared.Probe, dotnet, Path.Combine( output, PathNames.Measurement ), "TEST",
                    prepared.Metadata, compositor.Environment, PhysicalDisplay: false, Shapes: count, Fractional: args.Has( CliOptions.Fractional ),
                    FinishedToolbar: args.Has( CliOptions.FinishedToolbar ) ), budget.Token )
                .ConfigureAwait( false );

            Console.WriteLine( "Completed owned-compositor measurement. No owner desktop connection: " + output );

            return 0;
        }

        var campaign = new DesktopCampaign( root, output, prepared, dotnet, monitor!, sequence, inherited, args.Has( CliOptions.FinishedToolbar ), resumed );

        return await PhysicalRuns( campaign, budget.Token )
            .ConfigureAwait( false );
    }

    private static void ValidateResumeOptions( CommandArguments options )
    {
        if ( options.Optional( CliOptions.Resume ) is not null &&
             (!options.Has( CliOptions.RunOnDesktop ) ||
              new[] { CliOptions.App, CliOptions.Output, CliOptions.Probe, CliOptions.Pointer }.Any( option =>
                  options.Optional( option ) is not null )) )
        {
            throw new ArgumentException( "--resume requires --run-on-desktop and retains the original binaries and output." );
        }
    }

    private sealed record DesktopCampaign(
        string Root,
        string Output,
        PreparedMeasurement Prepared,
        string Dotnet,
        string Monitor,
        IReadOnlyList<string> Sequence,
        IReadOnlyDictionary<string, string> Inherited,
        bool FinishedToolbar,
        bool Resumed );

    private static async Task<int> PhysicalRuns( DesktopCampaign campaign, CancellationToken cancellation )
    {
        var output = campaign.Output;
        var results = campaign.Prepared.Runs;
        if ( campaign.Resumed )
        {
            await CampaignResume
                .RecordResume( output, results.Count, campaign.Prepared.Metadata, MeasurementProvenance.HarnessHashes( campaign.Root ), cancellation )
                .ConfigureAwait( false );

            Console.WriteLine( $"Resuming with {results.Count} complete runs; original build and per-run receipts retained." );
        }

        await PhysicalMeasurement
            .WriteReceipt( Path.Combine( output, PathNames.RunsJson ), results, cancellation )
            .ConfigureAwait( false );

        Console.WriteLine( "Owner desktop campaign. Close private windows; screenshots capture the desktop. " +
                           "Keep hands off every key and mouse button: Ctrl+Alt is held during zoom and Ctrl+Alt+Delete closes windows." );

        Console.WriteLine( "Ctrl+C, Escape, SIGINT, SIGHUP and SIGTERM abort. Each run is limited to 90 seconds. Input is always released." );
        foreach ( var count in new[] { 200, 10000 } )
        {
            await SceneRuns( campaign, count, results, cancellation )
                .ConfigureAwait( false );
        }

        Console.WriteLine( "Finished; owner review remains required. No installation changes. Results: " + output );

        return 0;
    }

    private static async Task SceneRuns( DesktopCampaign campaign, int count, JsonArray results, CancellationToken cancellation )
    {
        var output = campaign.Output;
        var prepared = campaign.Prepared;
        var completed = results.Count( run => ReceiptValues.Number( run?[PropertyNames.Shapes] ) == count );
        for ( var index = completed; index < campaign.Sequence.Count; index++ )
        {
            cancellation.ThrowIfCancellationRequested( );
            var mode = campaign.Sequence[index];
            var destination = Path.Combine( output, $"shapes-{count}-{index + 1:00}-{mode}" );
            await MeasurementRetry
                .Run( destination, async ( folder, token ) =>
                {
                    await MachinePressure
                        .WaitForQuiet( cancellation: token )
                        .ConfigureAwait( false );

                    await PhysicalMeasurement
                        .Run( new( prepared.Binary, prepared.Pointer, prepared.Probe, campaign.Dotnet, folder, campaign.Monitor,
                            prepared.Metadata, campaign.Inherited, Shapes: count, Fractional: mode == TokenNames.Fractional,
                            FinishedToolbar: campaign.FinishedToolbar ), token )
                        .ConfigureAwait( false );
                }, cancellation )
                .ConfigureAwait( false );

            var run = JsonNode.Parse( await File
                .ReadAllTextAsync( Path.Combine( destination, PathNames.ResultsJson ), cancellation )
                .ConfigureAwait( false ) )!;

            run[PropertyNames.Mode] = mode;
            results.Add( run );
            await PhysicalMeasurement
                .WriteReceipt( Path.Combine( output, PathNames.RunsJson ), results, cancellation )
                .ConfigureAwait( false );
        }

        var sceneRuns = new JsonArray( results
            .Where( run => ReceiptValues.Number( run?[PropertyNames.Shapes] ) == count )
            .Select( run => run!.DeepClone( ) )
            .ToArray( ) );

        await PhysicalMeasurement
            .WriteReceipt( Path.Combine( output, $"decision-{count}.json" ), CampaignReceipts.Scaling( sceneRuns ), cancellation )
            .ConfigureAwait( false );
    }
}
