using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public enum ToolCommand
{
    Release,
    MacPreview,
    Daemon,
    Validate,
    Helpers,
    Demo,
    Measure,
    OwnerChecks,
    I18n,
    Fonts,
    Vendor,
    Docs,
    Package
}

public enum ToolOperation
{
    Record,
    Verify,
    Integration,
    Restart,
    Stop,
    InUse,
    Readability,
    Diagnostics,
    NativeCli,
    Phase5,
    Memory,
    Build,
    OwnedInput,
    Physical,
    Prepare,
    Run,
    ResumeManual,
    Startup,
    Smoke,
    Launch,
    Inventory,
    Subset,
    Tessera,
    Index,
    Identity,
    Aur,
    AurCheck,
    AurPush,
    Nix,
    Archive,
    Deb,
    Rpm,
    Repos,
    DeployRepos,
    InstallTest,
    Homebrew,
    Sums,
    Notes
}

public readonly record struct ToolInvocation( ToolCommand Command, ToolOperation Operation );

/// <summary>
/// External spelling is confined to one catalog. Help, usage, accepted options and required options all come from the same
/// per-operation definitions, so an option that one operation ignores is refused rather than silently accepted.
/// </summary>
public static class CliCommands
{
    /// <summary>
    /// One operation's options: "--name" is a flag and "--name VALUE" takes a value. Modes documents operations whose
    /// accepted options depend on a mode flag; their own parser refuses options that the selected mode ignores.
    /// </summary>
    private sealed record Definition( ToolCommand Command, ToolOperation Operation, string[] Required, string[] Optional, string[]? Modes = null );

    private static readonly string[] OwnerOptions =
    [
        "--output NEW_FOLDER", CliOptions.ViewOnly, "--runs N", "--root PATH", "--dotnet PATH",
        "--app BINARY", "--probe DLL", "--pointer BINARY", "--ordinary BINARY", "--companion BINARY"
    ];

    private static readonly string[] Gate = ["--input JSON"];

    // A recipe renders for a version and, with a release's checksums, pins its archives after checking the given archive.
    private static readonly string[] Rendering = ["--version X.Y.Z", "--checksums PATH", "--archive PATH", "--root PATH"];

    // A deb or rpm is built from the release archive in the output folder, or the one --archive names, with its checksums and manifest.
    private static readonly string[] Packaging = ["--version X.Y.Z", "--archive PATH", "--release N"];

    private static readonly IReadOnlyList<Definition> Definitions =
    [
        new( ToolCommand.I18n, ToolOperation.Inventory, [],
            ["--root PATH", "--output JSON", "--allow-list PATH", "--baseline PATH", "--write-baseline PATH", I18nOptions.Check,
                "--file PATH", "--moved-from PATH"] ),
        new( ToolCommand.Fonts, ToolOperation.Subset, ["--font PATH", "--text PATH", "--output PATH"], ["--face-index N"] ),
        new( ToolCommand.Vendor, ToolOperation.Tessera, ["--from PATH"], ["--root PATH", I18nOptions.Check] ),
        new( ToolCommand.Docs, ToolOperation.Index, [], ["--root PATH", I18nOptions.Check] ),
        new( ToolCommand.Package, ToolOperation.Identity, ["--identity JSON"], ["--root PATH", "--tag vX.Y.Z", "--repository OWNER/REPO"] ),
        new( ToolCommand.Package, ToolOperation.Aur, ["--identity JSON", "--output FOLDER"], ["--release N", .. Rendering] ),
        new( ToolCommand.Package, ToolOperation.AurCheck, ["--identity JSON", "--input FOLDER"], ["--checksums PATH", "--archive PATH"] ),
        new( ToolCommand.Package, ToolOperation.AurPush, ["--identity JSON", "--input FOLDER"],
            ["--version X.Y.Z", PackageOptions.DryRun, "--root PATH"] ),
        new( ToolCommand.Package, ToolOperation.Nix, ["--identity JSON", "--output PATH"], Rendering ),
        new( ToolCommand.Package, ToolOperation.Homebrew, ["--identity JSON", "--output PATH"], ["--version X.Y.Z", "--checksums PATH", "--root PATH"] ),
        new( ToolCommand.Package, ToolOperation.Sums, ["--identity JSON", "--input FOLDER"], ["--version X.Y.Z", "--root PATH"] ),
        new( ToolCommand.Package, ToolOperation.Notes, ["--identity JSON", "--input FOLDER", "--output PATH"],
            ["--version X.Y.Z", "--root PATH", PackageOptions.WindowsSigned] ),
        new( ToolCommand.Package, ToolOperation.Archive, ["--identity JSON", "--output FOLDER"],
            ["--version X.Y.Z", "--revision REV", PackageOptions.Development, "--root PATH", "--dotnet PATH"] ),
        new( ToolCommand.Package, ToolOperation.Deb, ["--identity JSON", "--output FOLDER"], Packaging ),
        new( ToolCommand.Package, ToolOperation.Rpm, ["--identity JSON", "--output FOLDER"], Packaging ),
        new( ToolCommand.Package, ToolOperation.Repos, ["--identity JSON", "--input FOLDER", "--output FOLDER"],
            ["--version X.Y.Z", PackageOptions.AllowUnsigned, "--root PATH"] ),
        new( ToolCommand.Package, ToolOperation.DeployRepos, ["--input FOLDER"], [] ),
        new( ToolCommand.Package, ToolOperation.InstallTest, ["--identity JSON", "--input FOLDER"],
            ["--version X.Y.Z", "--distribution ubuntu|debian-13|ubuntu-26.04|fedora|all", "--root PATH"] ),
        new( ToolCommand.Release, ToolOperation.Record, ["--root PATH"], [] ),
        new( ToolCommand.Release, ToolOperation.Verify, ["--root PATH"], [] ),
        new( ToolCommand.Release, ToolOperation.Integration, ["--root PATH", "--launcher PATH"], [] ),
        new( ToolCommand.MacPreview, ToolOperation.Build, ["--root PATH", "--output NEW_FOLDER"],
            ["--dotnet PATH", "--sign IDENTITY", "--keychain PATH", "--notary-key P8_FILE", "--notary-key-id ID", "--notary-issuer UUID"] ),
        new( ToolCommand.MacPreview, ToolOperation.Startup, ["--app PATH", "--output NEW_FOLDER"], ["--runs N"] ),
        new( ToolCommand.MacPreview, ToolOperation.Smoke, ["--app PATH", "--output NEW_FOLDER"], [CliOptions.WithScreen] ),
        new( ToolCommand.MacPreview, ToolOperation.Launch, ["--app PATH", "--output NEW_FOLDER"], [] ),
        new( ToolCommand.Daemon, ToolOperation.Restart, ["--release-root PATH", "--launcher PATH"], [] ),
        new( ToolCommand.Daemon, ToolOperation.Stop, ["--release-root PATH", "--launcher PATH"], [] ),
        new( ToolCommand.Daemon, ToolOperation.InUse, ["--release-root PATH"], [] ),
        new( ToolCommand.Validate, ToolOperation.Readability, [], ["--root PATH", "--dotnet PATH", "--shard INDEX/TOTAL"] ),
        new( ToolCommand.Validate, ToolOperation.Diagnostics, [], ["--root PATH", "--dotnet PATH", "--ordinary BINARY", "--diagnostics BINARY"] ),
        new( ToolCommand.Validate, ToolOperation.NativeCli, ["--binary PATH"], [] ),
        new( ToolCommand.Validate, ToolOperation.Phase5, Gate, ["--output JSON"] ),
        new( ToolCommand.Validate, ToolOperation.Memory, Gate, ["--output JSON"] ),
        new( ToolCommand.Helpers, ToolOperation.Build, ["--output PATH"], ["--root PATH", "--kind pointer|ime|all"] ),
        new( ToolCommand.Demo, ToolOperation.OwnedInput, ["--output PATH"], ["--root PATH", "--aquamarine PATH"] ),
        new( ToolCommand.Measure, ToolOperation.Physical, [], [
            CliOptions.PrepareOnly, CliOptions.RunOnDesktop, CliOptions.Nested, "--monitor NAME", "--output NEW_FOLDER", "--resume FOLDER", "--root PATH",
            "--dotnet PATH", "--app BINARY", "--probe DLL", "--pointer BINARY", "--runs N",
            CliOptions.FinishedToolbar, "--shapes 200|10000", "--scale FACTOR", CliOptions.Fractional, "--aquamarine PATH"
        ], [
            "--prepare-only [--output NEW_FOLDER] [--app BINARY] [--probe DLL] [--pointer BINARY] [--runs N] " +
            "[--finished-toolbar] [--root PATH] [--dotnet PATH]",
            "--run-on-desktop --monitor NAME [--output NEW_FOLDER] [--app BINARY] [--probe DLL] [--pointer BINARY] [--runs N] " +
            "[--finished-toolbar] [--root PATH] [--dotnet PATH]",
            "--run-on-desktop --monitor NAME --resume FOLDER [--runs N] [--finished-toolbar] [--root PATH] [--dotnet PATH]",
            "--nested [--output NEW_FOLDER] [--app BINARY] [--probe DLL] [--pointer BINARY] [--runs N] [--finished-toolbar] " +
            "[--shapes 200|10000] [--scale FACTOR] [--fractional] [--aquamarine PATH] [--root PATH] [--dotnet PATH]"
        ] ),
        new( ToolCommand.OwnerChecks, ToolOperation.Prepare, [], OwnerOptions ),
        new( ToolCommand.OwnerChecks, ToolOperation.Run, [CliOptions.RunOnDesktop, "--monitor NAME"], OwnerOptions ),
        new( ToolCommand.OwnerChecks, ToolOperation.ResumeManual, ["--output OWNER_FOLDER", "--monitor NAME"], ["--root PATH"] )
    ];

    public static IReadOnlyList<ToolInvocation> All { get; } = Definitions
        .Select( definition => new ToolInvocation( definition.Command, definition.Operation ) )
        .ToArray( );

    public static string Help => LocalNames.Usage +
                                 string.Join( '\n', Definitions.SelectMany( Lines ) ) +
                                 "\nsmtool --version\nRun `smtool COMMAND --help` or `smtool COMMAND OPERATION --help` for one command.";

    /// <summary>Usage for every operation of one command, as printed by `smtool COMMAND --help`.</summary>
    public static string CommandHelp( string command )
    {
        var definitions = Definitions
            .Where( definition => Name( definition.Command ) == command )
            .ToArray( );

        if ( definitions.Length == 0 )
        {
            throw new ArgumentException( "Unknown command: " + command );
        }

        return LocalNames.Usage + string.Join( '\n', definitions.SelectMany( Lines ) );
    }

    /// <summary>Usage for one operation, as printed by `smtool COMMAND OPERATION --help` and after a usage error.</summary>
    public static string Usage( ToolInvocation invocation ) => LocalNames.Usage + string.Join( '\n', Lines( Find( invocation ) ) );

    public static ToolInvocation Parse( string command, string operation )
    {
        foreach ( var invocation in All )
        {
            if ( Name( invocation.Command ) == command && Name( invocation.Operation ) == operation )
            {
                return invocation;
            }
        }

        throw new ArgumentException( "Unknown subcommand: " + command + " " + operation );
    }

    /// <summary>Parse an operation's options, refusing options it does not use and reporting missing required ones.</summary>
    public static CommandArguments Options( ToolInvocation invocation, IEnumerable<string> arguments )
    {
        var definition = Find( invocation );
        var entries = definition
            .Required.Concat( definition.Optional )
            .ToArray( );

        var values = entries
            .Where( entry => entry.Contains( ' ', StringComparison.Ordinal ) )
            .Select( OptionName );

        var flags = entries.Where( entry => !entry.Contains( ' ', StringComparison.Ordinal ) );
        try
        {
            var options = new CommandArguments( arguments, values, flags );
            foreach ( var entry in definition.Required )
            {
                var name = OptionName( entry );
                if ( !options.Has( name ) && options.Optional( name ) is null )
                {
                    throw new ArgumentException( "Required option: " + name );
                }
            }

            return options;
        }
        catch ( ArgumentException error )
        {
            throw new ArgumentException( error.Message + "\n" + Usage( invocation ), error );
        }
    }

    public static string Name<T>( T value ) where T : struct, Enum =>
        Regex
            .Replace( value.ToString( ), LocalNames.AZ09AZ, LocalNames.Value12 )
            .ToLowerInvariant( );

    private static Definition Find( ToolInvocation invocation ) =>
        Definitions.Single( definition => definition.Command == invocation.Command && definition.Operation == invocation.Operation );

    private static string OptionName( string entry ) => entry
        .Split( ' ' )[0];

    private static IEnumerable<string> Lines( Definition definition )
    {
        var prefix = $"smtool {Name( definition.Command )} {Name( definition.Operation )}";
        if ( definition.Modes is { } modes )
        {
            return modes.Select( mode => prefix + " " + mode );
        }

        var options = definition.Required.Concat( definition.Optional.Select( entry => "[" + entry + "]" ) );

        return [string.Join( ' ', [prefix, .. options] )];
    }
}

file static class LocalNames
{
    internal const string AZ09AZ = "([a-z0-9])([A-Z])";

    internal const string Usage = "Usage:\n";

    internal const string Value12 = "$1-$2";
}
