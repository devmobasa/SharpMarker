using System.Globalization;
using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static class OwnerChecks
{
    public const string ManualStageWarning = "The hands-off gate is finished. The next checks need your input; real clipboard contents will change.";

    /// <summary>The catalog has already refused options the operation does not use and required its desktop opt-in.</summary>
    public static async Task<int> Run( ToolOperation operation, CommandArguments options, string toolAssembly )
    {
        if ( operation is ToolOperation.Run or ToolOperation.ResumeManual && string.IsNullOrWhiteSpace( options.Optional( CliOptions.Monitor ) ) )
        {
            throw new ArgumentException( "Desktop checks require --monitor." );
        }

        var root = Path.GetFullPath( options.Optional( CliOptions.Root ) ?? Environment.CurrentDirectory );
        var dotnet = options.Optional( CliOptions.Dotnet ) ?? ToolProcess.Dotnet;
        var runs = int.Parse( options.Optional( CliOptions.Runs ) ?? "10", CultureInfo.InvariantCulture );
        _ = CampaignReceipts.Modes( runs );
        using var budget = new SignalBudget( TimeSpan.FromHours( 2 ) );
        await MeasurementProvenance
            .RequireClean( root, budget.Token )
            .ConfigureAwait( false );

        await MeasurementProvenance
            .RequireToolRevision( root, ToolRevision.Current, budget.Token )
            .ConfigureAwait( false );

        var inherited = EnvironmentSnapshot( );
        var output = Path.GetFullPath( options.Optional( CliOptions.Output ) ??
                                       Path.Combine( root, PathNames.Artifacts,
                                           PathNames.SmtoolOwnerChecks +
                                           DateTime.UtcNow.ToString( ValueFormats.YyyyMMddHHmmss, CultureInfo.InvariantCulture ) ) );

        if ( operation == ToolOperation.ResumeManual )
        {
            await ResumeManual( root, output, options.Require( CliOptions.Monitor ), inherited, budget.Token )
                .ConfigureAwait( false );

            return 0;
        }

        await Prepare( root, output, dotnet, runs, options, budget.Token )
            .ConfigureAwait( false );

        Console.WriteLine( "Prepared all checks without a compositor connection or installation: " + output );
        if ( operation == ToolOperation.Prepare )
        {
            return 0;
        }

        Console.WriteLine( "Close popups, private windows, other agents, builds and heavy apps. Automated checks take about 35 minutes." );
        Console.WriteLine( "Keep hands off every key: Ctrl+Alt is held during zoom and Ctrl+Alt+Delete closes windows on this desktop." );
        Console.WriteLine( "Screenshots capture your desktop. Ctrl+C, Escape, SIGTERM or SIGHUP abort; input and cursor are restored." );
        await OwnerManual
            .Prompt( "Enter to run on the chosen output, or Ctrl+C to stop: ", budget.Token )
            .ConfigureAwait( false );

        await OwnerWorker
            .Run( dotnet, [
                toolAssembly, "measure", "physical", CliOptions.RunOnDesktop, CliOptions.Resume,
                Path.Combine( output, PathNames.FinishedToolbar ), CliOptions.FinishedToolbar, CliOptions.Monitor, options.Require( CliOptions.Monitor ),
                CliOptions.Runs, runs.ToString( CultureInfo.InvariantCulture ), CliOptions.Dotnet, dotnet, CliOptions.Root, root
            ], root, inherited, budget.Token )
            .ConfigureAwait( false );

        if ( options.Has( CliOptions.ViewOnly ) )
        {
            Console.WriteLine( "Finished view-only campaign. Review receipts; no interactive checks or clipboard changes." );

            return 0;
        }

        Console.WriteLine( ManualStageWarning );
        await OwnerManual
            .Run( Path.Combine( output, PathNames.Ordinary, PathNames.SharpMarkerApp ), output, options.Require( CliOptions.Monitor ), inherited, budget.Token )
            .ConfigureAwait( false );

        Console.WriteLine( "Finished. Failures and skipped owner checks are not acceptance." );

        return 0;
    }

    internal static Dictionary<string, string> EnvironmentSnapshot( ) => Environment
        .GetEnvironmentVariables( )
        .Cast<System.Collections.DictionaryEntry>( )
        .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

    private static async Task Prepare( string root, string output, string dotnet, int runs, CommandArguments options, CancellationToken cancellation )
    {
        HarnessPreparation.NewDirectory( output );
        var gate = Path.Combine( output, PathNames.FinishedToolbar );
        await HarnessPreparation
            .Measurement( root, gate, dotnet, runs, finishedToolbar: true, options,
                cancellation )
            .ConfigureAwait( false );

        var ordinary = Path.Combine( output, PathNames.Ordinary, PathNames.SharpMarkerApp );
        var companion = Path.Combine( output, PathNames.Ordinary, PathNames.Configurator, ConfigTokens.ConfiguratorProfileNames.BundledExecutable );
        await BuildOrCopy( root, dotnet, ProtocolNames.SharpMarkerApp, ordinary, options.Optional( CliOptions.Ordinary ), cancellation )
            .ConfigureAwait( false );

        await BuildOrCopy( root, dotnet, ProtocolNames.SharpMarkerConfigurator, companion, options.Optional( CliOptions.Companion ), cancellation )
            .ConfigureAwait( false );

        var revision = await MeasurementProvenance
            .Revision( root, cancellation )
            .ConfigureAwait( false );

        var identity = await MeasurementProvenance
            .BinaryIdentity( ordinary, revision, cancellation )
            .ConfigureAwait( false );

        identity[ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( ordinary );
        var receipt = new JsonObject
        {
            [ProtocolNames.OrdinaryBinary] = identity,
            [ProtocolNames.CompanionBinary] = await CompanionIdentity( companion, revision, cancellation )
                .ConfigureAwait( false ),
            [ProtocolNames.OrdinaryBundleSha256] = HarnessPreparation.BundleHashes( ordinary ),
            [ProtocolNames.CompanionBundleSha256] = HarnessPreparation.BundleHashes( companion ),
            [ProtocolNames.DesktopInput] = false,
            [PropertyNames.Installed] = false,
            [ProtocolNames.FinishedToolbar] = true,
            [ProtocolNames.ViewOnly] = options.Has( CliOptions.ViewOnly ),
            [ProtocolNames.RunsPerScene] = runs,
            [ProtocolNames.SmtoolRevision] = ToolRevision.Current,
            [ProtocolNames.PreparedAtUtc] = DateTime.UtcNow.ToString( ValueFormats.O, CultureInfo.InvariantCulture )
        };

        await PhysicalMeasurement
            .WriteReceipt( Path.Combine( output, PathNames.PreparationJson ), receipt, cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>The prepared Configurator companion, at the release path the overlay starts it from.</summary>
    private static string PreparedCompanion( string output ) =>
        Path.Combine( output, PathNames.Ordinary, PathNames.Configurator, ConfigTokens.ConfiguratorProfileNames.BundledExecutable );

    /// <summary>
    /// Publishes <paramref name="project"/> as <paramref name="binary"/>, renaming its executable as a release does, or copies a supplied one.
    /// </summary>
    private static async Task BuildOrCopy( string root, string dotnet, string project, string binary, string? supplied, CancellationToken cancellation )
    {
        if ( supplied is not null )
        {
            HarnessPreparation.CopyBundle( supplied, binary );

            return;
        }

        // As a release installs them, the overlay and its Configurator companion are both Native AOT.
        var folder = Path.GetDirectoryName( binary )!;
        await HarnessPreparation
            .Publish( root, dotnet, $"src/{project}/{project}.csproj", folder, native: true, diagnostics: false, cancellation )
            .ConfigureAwait( false );

        var published = Path.Combine( folder, project );
        if ( published != binary )
        {
            File.Move( published, binary );
        }
    }

    public static async Task<JsonObject> CompanionIdentity( string binary, string revision, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( binary, [CliOptions.Version], environment: new Dictionary<string, string> { [PropertyNames.PATH] = "/usr/bin:/bin" },
                timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation )
            .ConfigureAwait( false );

        var version = result.Output.Trim( );
        if ( result.ExitCode != 0 || !version.EndsWith( "+" + revision, StringComparison.Ordinal ) || version.Contains( '\n' ) )
        {
            throw new ArgumentException( "Configurator companion revision does not match the prepared checkout." );
        }

        return new JsonObject { [ProtocolNames.BinaryVersion] = version, [ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( binary ) };
    }

    private static async Task ResumeManual( string root, string output, string monitor, IReadOnlyDictionary<string, string> inherited,
        CancellationToken cancellation )
    {
        await ValidateManualResume( output, monitor, cancellation )
            .ConfigureAwait( false );

        var preparation = CampaignResume.ReadObject( Path.Combine( output, PathNames.PreparationJson ) );
        var revision = Text( preparation[ProtocolNames.OrdinaryBinary]?[ProtocolNames.BinarySourceCommit] );
        var resume = new JsonObject
        {
            [ProtocolNames.MeasuredSourceCommit] = revision,
            [ProtocolNames.OrdinaryBinary] = preparation[ProtocolNames.OrdinaryBinary]!.DeepClone( ),
            [ProtocolNames.CompanionBinary] = preparation[ProtocolNames.CompanionBinary]!.DeepClone( ),
            [ProtocolNames.RunnerCommit] = await MeasurementProvenance
                .Revision( root, cancellation )
                .ConfigureAwait( false ),
            [ProtocolNames.SmtoolRevision] = ToolRevision.Current,
            [ProtocolNames.RepeatedMeasurements] = false
        };

        var eventPath = Path.Combine( output, PathNames.ManualResumeJson );
        if ( File.Exists( eventPath ) )
        {
            eventPath = Path.Combine( output, PathNames.ManualResume +
                                              Guid
                                                  .NewGuid( )
                                                  .ToString( ConfigTokens.GuidFormats.Compact ) +
                                              PathNames.Json );
        }

        await PhysicalMeasurement
            .WriteReceipt( eventPath, resume, cancellation )
            .ConfigureAwait( false );

        Console.WriteLine( "Reusing original measured binaries and receipts; no rebuilding or repeated measurements." );
        Console.WriteLine( ManualStageWarning );
        await OwnerManual
            .Run( Path.Combine( output, PathNames.Ordinary, PathNames.SharpMarkerApp ), output, monitor, inherited, cancellation )
            .ConfigureAwait( false );
    }

    public static async Task ValidateManualResume( string output, string monitor, CancellationToken cancellation )
    {
        if ( File.Exists( Path.Combine( output, PathNames.OwnerChecksJson ) ) )
        {
            throw new ArgumentException( "Manual receipts already exist; do not overwrite an owner result." );
        }

        var receipt = CampaignResume.ReadObject( Path.Combine( output, PathNames.PreparationJson ) );
        var revision = Text( receipt[ProtocolNames.OrdinaryBinary]?[ProtocolNames.BinarySourceCommit] );
        var binary = Path.Combine( output, PathNames.Ordinary, PathNames.SharpMarkerApp );
        var identity = await MeasurementProvenance
            .BinaryIdentity( binary, revision, cancellation )
            .ConfigureAwait( false );

        identity[ProtocolNames.BinarySha256] = MeasurementProvenance.HashFile( binary );
        var companion = await CompanionIdentity( PreparedCompanion( output ), revision, cancellation )
            .ConfigureAwait( false );

        if ( !JsonNode.DeepEquals( identity, receipt[ProtocolNames.OrdinaryBinary] ) ||
             !JsonNode.DeepEquals( companion, receipt[ProtocolNames.CompanionBinary] ) )
        {
            throw new ArgumentException( "Prepared binary identities changed; do not reuse these receipts." );
        }

        if ( !JsonNode.DeepEquals( receipt[ProtocolNames.OrdinaryBundleSha256], HarnessPreparation.BundleHashes( binary ) ) ||
             !JsonNode.DeepEquals( receipt[ProtocolNames.CompanionBundleSha256],
                 HarnessPreparation.BundleHashes( PreparedCompanion( output ) ) ) )
        {
            throw new ArgumentException( "Prepared companion or ordinary dependencies changed; do not reuse these receipts." );
        }

        var sequence = CampaignReceipts.Modes( ( int ) Number( receipt[ProtocolNames.RunsPerScene] ) );
        var prepared = await CampaignResume
            .Load( Path.Combine( output, PathNames.FinishedToolbar ), monitor, sequence, revision, true, cancellation )
            .ConfigureAwait( false );

        if ( prepared.Runs.Count != sequence.Count * 2 )
        {
            throw new ArgumentException( "The original hands-off campaign is incomplete." );
        }
    }
}
