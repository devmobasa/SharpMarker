using System.Globalization;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

internal static class ConfigCheck
{
    internal const string BindingsPrefix = PropertyNames.Keybindings + ".";

    private const string TemplatesPath = SettingNames.Boards + "." + PropertyNames.Templates;

    private const string ProfilesPath = RenderProfileNames.Section + "." + RenderProfileNames.ProfilesKey;

    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output )
    {
        var store = new ConfigurationStore( paths, options.Config );
        var loaded = store
            .LoadAsync( )
            .GetAwaiter( )
            .GetResult( );

        var text = CliText.For( options.Language );
        var issues = ConfigurationAudit.Issues( loaded );
        var bindings = ConfigurationAudit.Bindings( loaded );

        output.WriteLine( text.Format( CliCaption.ConfigPath, store.WritePath ) );
        output.WriteLine( text.Captions[NativeFiles.Exists( store.WritePath ) ? CliCaption.ConfigExists : CliCaption.ConfigMissing] );
        if ( loaded.ReadPath != store.WritePath )
        {
            output.WriteLine( text.Format( CliCaption.ConfigSource, loaded.ReadPath ?? text.Captions[CliCaption.ConfigDefaults] ) );
        }

        if ( !issues.IsEmpty || !bindings.IsEmpty )
        {
            var language = ApplicationLanguages.Shipped.ForLaunch( options.Language ).Resolve( UiLanguageNames.Automatic ).Text.Runtime;
            var catalogue = new CommandCatalog( loaded.Config, language.Commands, language.Drag );
            foreach ( var (_, message) in DescribeIssues( text, language.Configuration, loaded.Config, issues, catalogue ) )
            {
                output.WriteLine( message );
            }

            foreach ( var issue in bindings )
            {
                output.WriteLine( DescribeBinding( text, catalogue, issue ) );
            }

            output.WriteLine( text.Captions[CliCaption.ConfigNext] );

            return CliExit.Failed;
        }

        return CliExit.Done;
    }

    internal static IEnumerable<(ConfigIssue Issue, string Message)> DescribeIssues( CliText text, ConfigurationNoticesText notices, AppConfig config,
        IReadOnlyList<ConfigIssue> issues, CommandCatalog catalogue )
    {
        if ( issues.Count == 0 )
        {
            yield break;
        }

        var effective = JsonSerializer.SerializeToElement( config, ConfigJson.Default.AppConfig );
        var rejected = RejectedRows( issues );
        foreach ( var issue in issues )
        {
            var value = EffectiveValue( issue, rejected, effective, text, catalogue );
            var message = text.Format( CliCaption.ConfigIssue, issue.Path, issue.Key ?? ConfigTokens.StorageNames.CurrentDirectory,
                notices.Error( issue.Error ), value );

            yield return (issue, message);
        }
    }

    private static string EffectiveValue( ConfigIssue issue, Dictionary<string, int[]> rejected, JsonElement effective, CliText text,
        CommandCatalog catalogue )
    {
        if ( issue.Key is null )
        {
            return text.Captions[CliCaption.ConfigSourceAbove];
        }

        if ( issue.Error == SettingsError.UnknownKey )
        {
            return text.Captions[CliCaption.ConfigNoValue];
        }

        if ( issue.Key.StartsWith( BindingsPrefix, StringComparison.Ordinal ) )
        {
            var name = issue.Key[BindingsPrefix.Length..];
            if ( CommandSpecifications.ByName.TryGetValue( name, out var command ) )
            {
                return EffectiveBindings( catalogue, text, command.Id );
            }

            return CommandId.TryParse( name, out var id ) ? EffectiveBindings( catalogue, text, id ) : text.Captions[CliCaption.ConfigNoValue];
        }

        if ( issue.Error == SettingsError.UnknownFont )
        {
            return text.Captions[CliCaption.ConfigFontKept];
        }

        var path = MapCollectionIndex( issue.Key, rejected );

        return path is null ? text.Captions[CliCaption.ConfigNoValue] : JsonValueAt( effective, path ) ?? text.Captions[CliCaption.ConfigNoValue];
    }

    /// <summary>The reader removes rejected rows, so an authored index may no longer name the same row in the effective configuration.</summary>
    private static string? MapCollectionIndex( string path, Dictionary<string, int[]> rejected )
    {
        var fields = path.Split( '.' );
        if ( CollectionRow( fields ) is not { } row || !rejected.TryGetValue( row.Collection, out var skipped ) )
        {
            return path;
        }

        var position = Array.BinarySearch( skipped, row.Index );
        if ( position >= 0 )
        {
            return null;
        }

        fields[2] = (row.Index - ~position).ToString( CultureInfo.InvariantCulture );

        return string.Join( '.', fields );
    }

    private static Dictionary<string, int[]> RejectedRows( IEnumerable<ConfigIssue> issues ) => issues
        .Where( issue => issue.Key is not null && issue.Error is SettingsError.InvalidValue or SettingsError.DuplicateKey )
        .Select( issue => issue.Key!.Split( '.' ) )
        .Where( fields => fields.Length == 3 )
        .Select( CollectionRow )
        .OfType<(string Collection, int Index)>( )
        .GroupBy( row => row.Collection, row => row.Index, StringComparer.Ordinal )
        .ToDictionary( group => group.Key, OrderedIndices, StringComparer.Ordinal );

    private static int[] OrderedIndices( IEnumerable<int> indices ) => [.. indices.Distinct( ).Order( )];

    private static (string Collection, int Index)? CollectionRow( string[] fields )
    {
        if ( fields.Length < 3 || !int.TryParse( fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var index ) )
        {
            return null;
        }

        var path = $"{fields[0]}.{fields[1]}";

        return path is TemplatesPath or ProfilesPath ? (path, index) : null;
    }

    private static string? JsonValueAt( JsonElement value, string path )
    {
        foreach ( var key in path.Split( '.' ) )
        {
            if ( value.ValueKind == JsonValueKind.Object && value.TryGetProperty( key, out var property ) )
            {
                value = property;
            }
            else if ( value.ValueKind == JsonValueKind.Array && int.TryParse( key, out var index ) && index >= 0 && index < value.GetArrayLength( ) )
            {
                value = value[index];
            }
            else
            {
                return null;
            }
        }

        return JsonSerializer.Serialize( value, CliJson.Default.JsonElement );
    }

    internal static string DescribeBinding( CliText text, CommandCatalog catalogue, BindingIssue issue )
    {
        var reason = BindingReason( text, issue );
        var effective = EffectiveBindings( catalogue, text, issue.Command );

        return text.Format( CliCaption.ConfigBinding, issue.Command.Value, reason, effective );
    }

    private static string BindingReason( CliText text, BindingIssue issue ) => issue.Kind switch
    {
        BindingIssueKind.UnknownCommand => text.Captions[CliCaption.ConfigUnknownCommand],
        BindingIssueKind.Collision => text.Format( CliCaption.ConfigCollision, issue.Winner.GetValueOrDefault( ).Value, issue.Binding ),
        _ => text.Format( CliCaption.ConfigInvalidBinding, issue.Binding )
    };

    private static string EffectiveBindings( CommandCatalog catalogue, CliText text, CommandId id )
    {
        if ( !CommandSpecifications.ById.ContainsKey( id ) )
        {
            return text.Captions[CliCaption.ConfigNoValue];
        }

        var bindings = catalogue.Bindings( id );
        if ( bindings.IsEmpty )
        {
            return text.Captions[CliCaption.ConfigNoBinding];
        }

        return string.Join( ", ", bindings.Select( binding => binding.Display ) );
    }
}
