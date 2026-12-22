using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.App;

internal static class KeymapCommand
{
    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors )
    {
        var language = ApplicationLanguages.Shipped
            .ForLaunch( options.Language )
            .Resolve( UiLanguageNames.Automatic ).Text;

        var loaded = new ConfigurationStore( paths, options.Config ).Load( );
        if ( loaded.FileIssue is { } failure )
        {
            var reason = language.Runtime.Configuration.Error( failure.Error );
            var message = language.Cli.Format( CliCaption.KeymapReadFailed, failure.Path, reason );
            var next = options.Config is null ? CliCaption.CheckConfiguration : CliCaption.KeymapCheckSelectedConfiguration;
            var code = failure.Error is SettingsError.Io or SettingsError.SymbolicLink ? CliErrorCode.Unavailable : CliErrorCode.Refused;

            return CliOutput.Fail( options.Json, code, CliOutput.WithNextStep( message, language.Cli.Captions[next] ), CliExit.Failed, errors, output );
        }

        var catalog = new CommandCatalog( loaded.Config, language.Runtime.Commands, language.Runtime.Drag );
        var groups = Groups( catalog );
        var report = new KeymapReport( loaded.WritePath, loaded.ReadPath, groups, Problems( loaded, language, catalog, groups ) );
        if ( options.Json )
        {
            CliOutput.Write( output, report, context => context.KeymapReport );
        }
        else
        {
            Print( output, language.Cli, report );
        }

        return CliExit.Done;
    }

    private static KeymapGroup[] Groups( CommandCatalog catalog ) =>
    [
        .. catalog
            .Keymap( )
            .Select( group => new KeymapGroup( CommandGroups.Key( group.Key ), group.First( ).Binding.Commands[0].Category, [.. group.Select( Shortcut )] ) )
    ];

    private static KeymapShortcut Shortcut( KeymapBinding row )
    {
        var binding = row.Binding;
        var commands = binding.Commands.Select( command => new KeymapAction( command.Id.Value, command.Label, row.ScopeFor( command ) ) );
        var conflicts = binding.Conflicts.Select( command => new KeymapConflict( command.Id.Value, command.Label ) );

        return new( binding.Display, binding.Source, [.. commands], [.. conflicts] );
    }

    private static KeymapProblem[] Problems( ConfigLoadResult loaded, ApplicationText language, CommandCatalog catalog, KeymapGroup[] groups )
    {
        var issues = loaded.Issues
            .Where( IsShortcutIssue )
            .ToArray( );

        var reader = ConfigCheck
            .DescribeIssues( language.Cli, language.Runtime.Configuration, loaded.Config, issues, catalog )
            .Select( item => new KeymapProblem( CliOutput.Token( item.Issue.Error ), null, item.Issue.Key, null, item.Message ) );

        var canvas = groups
            .SelectMany( group => group.Bindings )
            .Where( row => row.Commands[0].Context == KeymapScope.Canvas )
            .ToArray( );

        var bindings = ConfigurationAudit
            .Bindings( loaded )
            .Where( issue => issue.Kind != BindingIssueKind.Collision || !canvas.Any( row => row.Key == issue.Binding ) )
            .Select( issue => BindingProblem( language.Cli, catalog, issue ) );

        return [.. reader, .. bindings, .. CanvasConflicts( language.Cli, canvas )];
    }

    private static bool IsShortcutIssue( ConfigIssue issue ) =>
        issue.Key is PropertyNames.Keybindings or DragSettingNames.ShapeDragModifierKeysPath ||
        issue.Key?.StartsWith( ConfigCheck.BindingsPrefix, StringComparison.Ordinal ) == true;

    private static KeymapProblem BindingProblem( CliText text, CommandCatalog catalog, BindingIssue issue )
    {
        var key = issue.Kind == BindingIssueKind.UnknownCommand ? null : issue.Binding;
        var message = ConfigCheck.DescribeBinding( text, catalog, issue );

        return new( CliOutput.Token( issue.Kind ), issue.Command.Value, key, issue.Winner?.Value, message );
    }

    private static IEnumerable<KeymapProblem> CanvasConflicts( CliText text, KeymapShortcut[] canvas )
    {
        foreach ( var row in canvas )
        {
            foreach ( var command in row.Conflicts )
            {
                var message = text.Format( CliCaption.KeymapCanvasConflict, command.Label, row.Key );

                yield return new( CliOutput.Token( BindingIssueKind.Collision ), command.Id, row.Key, row.Commands[0].Id, message );
            }
        }
    }

    private static void Print( TextWriter output, CliText text, KeymapReport report )
    {
        output.WriteLine( text.Format( CliCaption.ConfigPath, report.ConfigPath ) );
        output.WriteLine( text.Format( CliCaption.ConfigSource, report.ReadPath ?? text.Captions[CliCaption.ConfigDefaults] ) );
        foreach ( var group in report.Groups )
        {
            output.WriteLine( );
            output.WriteLine( group.Label );
            foreach ( var binding in group.Bindings )
            {
                PrintBinding( output, text, binding );
            }
        }

        if ( report.Problems.Length == 0 )
        {
            return;
        }

        output.WriteLine( );
        output.WriteLine( text.Captions[CliCaption.KeymapProblems] );
        foreach ( var problem in report.Problems )
        {
            output.WriteLine( problem.Message );
        }
    }

    private static void PrintBinding( TextWriter output, CliText text, KeymapShortcut binding )
    {
        var source = binding.Origin == ShortcutSource.Configuration ? CliCaption.KeymapConfigured : CliCaption.KeymapDefault;
        var commands = string.Join( " / ", binding.Commands.Select( command => DescribeAction( text, command ) ) );
        output.WriteLine( text.Format( CliCaption.KeymapRow, binding.Key, commands, text.Captions[source] ) );
        if ( binding.Conflicts.Length > 0 )
        {
            var conflicts = string.Join( " / ", binding.Conflicts.Select( command => command.Label ) );
            output.WriteLine( text.Format( CliCaption.KeymapConflicts, conflicts ) );
        }
    }

    private static string DescribeAction( CliText text, KeymapAction command ) => command.Context switch
    {
        KeymapScope.TextEditing => text.Format( CliCaption.KeymapTextEditing, command.Label ),
        KeymapScope.ShapeDrag => text.Format( CliCaption.KeymapShapeDrag, command.Label ),
        KeymapScope.OutsideShapeDrag => text.Format( CliCaption.KeymapOutsideShapeDrag, command.Label ),
        KeymapScope.SelectTool => text.Format( CliCaption.KeymapSelectTool, command.Label ),
        KeymapScope.Selection => text.Format( CliCaption.KeymapSelection, command.Label ),
        KeymapScope.Canvas => text.Format( CliCaption.KeymapCanvas, command.Label ),
        _ => command.Label
    };
}

internal sealed record KeymapReport( string ConfigPath, string? ReadPath, KeymapGroup[] Groups, KeymapProblem[] Problems )
{
    public int Version => CliOutput.Version;
}

internal sealed record KeymapGroup( string Id, string Label, KeymapShortcut[] Bindings );

internal sealed record KeymapShortcut( string Key, [property: JsonIgnore] ShortcutSource Origin, KeymapAction[] Commands, KeymapConflict[] Conflicts )
{
    public string Source => CliOutput.Token( Origin );
}

internal sealed record KeymapAction( string Id, string Label, [property: JsonIgnore] KeymapScope Context )
{
    public string Scope => CliOutput.Token( Context );
}

internal sealed record KeymapConflict( string Id, string Label );

internal sealed record KeymapProblem( string Kind, string? CommandId, string? Key, string? WinnerId, string Message );
