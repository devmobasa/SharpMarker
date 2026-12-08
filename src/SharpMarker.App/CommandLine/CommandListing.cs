using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Services;

namespace SharpMarker.App;

internal static class CommandListing
{
    internal static int Print( LaunchOptions options, AppPaths paths, TextWriter output, TimeProvider time )
    {
        if ( options.Json )
        {
            var live = RemoteCommands.Request( paths, new( RemoteRequestKind.ListCommands, Language: RemoteCommands.ReplyLanguage( options.Language ) ), time );
            if ( live is { Code: RemoteReplyCode.Done, Data: { } data } )
            {
                CliOutput.Write( output, data, context => context.JsonElement );

                return CliExit.Done;
            }

            var config = new ConfigurationStore( paths ).Load( ).Config;
            var text = ApplicationLanguages.Shipped
                .ForLaunch( options.Language )
                .Resolve( config.Ui.Language ).Text.Runtime;

            var catalogue = new CommandCatalog( config, text.Commands, text.Drag );
            CliOutput.Write( output, Describe( catalogue, text, config ), context => context.CommandList );

            return CliExit.Done;
        }

        foreach ( var command in DaemonCommands.All )
        {
            var alias = command.WayscriberAlias ? " (Wayscriber name)" : "";
            output.WriteLine( command.Name + "\t" + command.Label + alias );
        }

        return CliExit.Done;
    }

    internal static CommandList Describe( CommandCatalog catalogue, UiText text, AppConfig config, Func<string, string?>? refusal = null )
    {
        var defaults = new CommandCatalog( new AppConfig( ), text.Commands, text.Drag );
        var commands = catalogue.All
            .Where( command => CommandArguments.CanCall( command.Specification ) )
            .Select( command => Row( catalogue, defaults, command, refusal ) );

        var aliases = DaemonCommands.All
            .Where( command => command.WayscriberAlias )
            .Select( command => Alias( catalogue, defaults, command, text, config, refusal ) );

        return new( [.. commands.Concat( aliases ).OrderBy( command => command.Name, StringComparer.Ordinal )] );
    }

    private static CommandListEntry Row( CommandCatalog catalogue, CommandCatalog defaults, CommandDef command, Func<string, string?>? refusal )
    {
        var reason = refusal?.Invoke( command.Name );
        var valueKind = CommandArguments.Kind( command.Name );
        var defaultKeys = defaults.Bindings( command.Id ).Select( binding => binding.Display );
        var currentKeys = catalogue.Bindings( command.Id ).Select( binding => binding.Display );

        return new( command.Name, command.Label, command.Name, false )
        {
            Id = command.Id.Value,
            Category = command.Category,
            Keywords = command.Keywords,
            DefaultKeys = [.. defaultKeys],
            CurrentKeys = [.. currentKeys],
            TakesValue = valueKind is not null,
            RequiresValue = CommandArguments.RequiresValue( command.Specification ),
            ValueKind = valueKind is { } kind ? CliOutput.Token( kind ) : null,
            Available = refusal is null ? null : reason is null,
            Reason = reason
        };
    }

    private static CommandListEntry Alias( CommandCatalog catalogue, CommandCatalog defaults, DaemonCommand alias, UiText text, AppConfig config,
        Func<string, string?>? refusal )
    {
        var target = alias.Control switch
        {
            DaemonControl.TogglePassthrough => CommandNames.TogglePassthrough,
            DaemonControl.DrawToggle => CommandNames.PassthroughDrawToggle,
            _ => DaemonCommands.ResolveInDaemon( alias.CommandName ?? alias.Name, config )
        };

        if ( CommandSpecifications.ByName.ContainsKey( target ) )
        {
            return Row( catalogue, defaults, catalogue.Get( target ), refusal ) with
            { Name = alias.Name, CommandName = alias.CommandName, WayscriberAlias = true };
        }

        var allowed = config.Daemon.AllowRemoteControl;
        var label = ControlLabel( text, catalogue, alias.Control );

        return new( alias.Name, label, alias.CommandName, true )
        {
            Category = catalogue.Get( CommandNames.TogglePassthrough ).Category,
            Available = refusal is null ? null : allowed,
            Reason = refusal is not null && !allowed ? text.Feedback.Results[ResultTextKey.RemoteControlDisabled] : null
        };
    }

    internal static string ControlLabel( UiText text, CommandCatalog catalogue, DaemonControl control ) => control switch
    {
        DaemonControl.DrawOn => text.Passthrough.DrawingHeld,
        DaemonControl.DrawOff => text.Passthrough.PassThrough,
        DaemonControl.DrawToggle => catalogue.Get( CommandNames.PassthroughDrawToggle ).Label,
        _ => catalogue.Get( CommandNames.TogglePassthrough ).Label
    };
}

internal sealed record CommandList( CommandListEntry[] Commands )
{
    public int Version => CliOutput.Version;
}

internal sealed record CommandListEntry( string Name, string Label, string? CommandName, bool WayscriberAlias )
{
    public string Id { get; init; } = Name;

    public string? Category { get; init; }

    public string? Keywords { get; init; }

    public string[] DefaultKeys { get; init; } = [];

    public string[] CurrentKeys { get; init; } = [];

    public bool TakesValue { get; init; }

    public bool RequiresValue { get; init; }

    public string? ValueKind { get; init; }

    public bool? Available { get; init; }

    public string? Reason { get; init; }
}
