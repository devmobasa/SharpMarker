using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.Config;

/// <summary>Recovers each authored key independently, using source-generated metadata rather than reflection.</summary>
internal static partial class ConfigReader
{
    private static readonly JsonDocumentOptions DocumentOptions = new( ) { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };

    /// <summary>A new configuration as JSON, which each read copies and merges the authored keys into.</summary>
    private static readonly JsonObject Defaults = JsonSerializer.SerializeToNode( new AppConfig( ), ConfigJson.Default.AppConfig )!.AsObject( );

    private static readonly JsonSerializerOptions Indented = new( ) { WriteIndented = true };

    internal static SettingsReadResult<AppConfig> Read( byte[] bytes )
    {
        using var document = JsonDocument.Parse( bytes, DocumentOptions );
        var defaults = Defaults.DeepClone( ).AsObject( );
        var issues = ImmutableArray.CreateBuilder<SettingsIssue>( );
        var order = ImmutableArray.CreateBuilder<CommandId>( );
        Merge( document.RootElement, defaults, ConfigJson.Default.AppConfig, "", issues, order );
        FlagRepeatedSessionPath( document.RootElement, issues );
        ValidateRenderProfiles( defaults, issues );
        var config = defaults.Deserialize( ConfigJson.Default.AppConfig )!;

        return new( config.Normalize( ) with { KeybindingOrder = order.ToImmutable( ) } ) { AuthoredValue = config, Issues = issues.ToImmutable( ) };
    }

    private static void FlagRepeatedSessionPath( JsonElement root, ImmutableArray<SettingsIssue>.Builder issues )
    {
        if ( !issues.Any( issue => issue is { Key: SettingNames.Session, Error: SettingsError.DuplicateKey } ) ||
             issues.Any( issue => issue is { Key: LocalNames.SessionPath, Error: SettingsError.DuplicateKey } ) )
        {
            return;
        }

        var paths = root.EnumerateObject( )
            .Where( property => property.Name.Equals( SettingNames.Session, StringComparison.OrdinalIgnoreCase ) &&
                property.Value.ValueKind == JsonValueKind.Object )
            .SelectMany( property => property.Value.EnumerateObject( ) )
            .Where( property => property.Name.Equals( LocalNames.SessionPathKey, StringComparison.OrdinalIgnoreCase ) );
        if ( paths.Skip( 1 ).Any( ) )
        {
            issues.Add( new( LocalNames.SessionPath, SettingsError.DuplicateKey ) );
        }
    }

    private static void ReadLanguage( JsonElement authored, JsonObject section, ImmutableArray<SettingsIssue>.Builder issues )
    {
        var value = authored.ValueKind == JsonValueKind.String ? authored.GetString( ) : null;
        var language = UiLanguages.CanonicalSetting( value );
        if ( language is null )
        {
            issues.Add( new( UiLanguageNames.Path, SettingsError.InvalidValue ) );
            language = UiLanguageNames.English;
        }

        section[UiLanguageNames.Language] = language;
    }

    private static void Merge( JsonElement source, JsonObject destination, JsonTypeInfo info, string prefix, ImmutableArray<SettingsIssue>.Builder issues,
        ImmutableArray<CommandId>.Builder order )
    {
        var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        foreach ( var entry in source.EnumerateObject( ) )
        {
            var property = info.Properties.FirstOrDefault( item => item.Set is not null && item.Name.Equals( entry.Name, StringComparison.OrdinalIgnoreCase ) );
            if ( property is null )
            {
                ReportUnknownKey( prefix + entry.Name, issues );

                continue;
            }

            var key = prefix + property.Name;
            if ( entry.Name != property.Name )
            {
                issues.Add( new( key, SettingsError.KeyAlias ) );
            }

            if ( !seen.Add( property.Name ) )
            {
                issues.Add( new( key, SettingsError.DuplicateKey ) );
            }

            if ( key == UiLanguageNames.Path )
            {
                ReadLanguage( entry.Value, destination, issues );

                continue;
            }

            if ( property.Name == TokenNames.Keybindings && prefix.Length == 0 )
            {
                Bindings( entry.Value, destination, issues, order );

                continue;
            }

            if ( property.Name == LocalNames.Templates && prefix == LocalNames.Boards )
            {
                Templates( entry.Value, destination, issues );

                continue;
            }

            if ( property.Name == RenderProfileNames.ProfilesKey && prefix == RenderProfileNames.Section + "." )
            {
                ReadProfiles( entry.Value, destination, issues );

                continue;
            }

            var metadata = ConfigJson.Default.GetTypeInfo( property.PropertyType )!;
            SeedOptionalSection( destination, property.Name, metadata, entry.Value );
            if ( metadata.Kind == JsonTypeInfoKind.Object && destination[property.Name] is JsonObject section )
            {
                if ( entry.Value.ValueKind == JsonValueKind.Object )
                {
                    Merge( entry.Value, section, metadata, key + LocalNames.CurrentDirectory, issues, order );
                }
                else
                {
                    issues.Add( new( key, SettingsError.InvalidValue ) );
                }

                continue;
            }

            if ( entry.Value.ValueKind == JsonValueKind.Null && destination[property.Name] is not null )
            {
                issues.Add( new( key, SettingsError.InvalidValue ) );

                continue;
            }

            try
            {
                var value = JsonSerializer.Deserialize( entry.Value, metadata );
                if ( key == ToggleShortcut.Path && !ToggleShortcut.IsValid( value as string ) )
                {
                    issues.Add( new( key, SettingsError.InvalidValue ) );

                    continue;
                }

                if ( key == UiAccentNames.Path && !UiAccentNames.IsValid( value as string ) )
                {
                    issues.Add( new( key, SettingsError.InvalidValue ) );

                    continue;
                }

                if ( !IsInputValueValid( prefix, property.Name, value, entry.Value ) )
                {
                    issues.Add( new( key, SettingsError.InvalidValue ) );

                    continue;
                }

                if ( value is float number && !float.IsFinite( number ) )
                {
                    issues.Add( new( key, SettingsError.InvalidValue ) );

                    continue;
                }

                destination[property.Name] = ParseAuthoredValue( entry.Value );
            }
            catch ( JsonException )
            {
                issues.Add( new( key, SettingsError.InvalidValue ) );
            }
        }
    }

    /// <summary>Reports a key no setting has. The schema line of an editor, which only the top level may hold, is not a mistake.</summary>
    private static void ReportUnknownKey( string key, ImmutableArray<SettingsIssue>.Builder issues )
    {
        if ( key != SettingNames.Schema )
        {
            issues.Add( new( key, SettingsError.UnknownKey ) );
        }
    }

    private static bool IsInputValueValid( string prefix, string name, object? value, JsonElement authored )
    {
        if ( value is FingerDrawing )
        {
            return authored.ValueKind == JsonValueKind.String && authored.GetString( ) is TouchNames.Always or TouchNames.UnlessPenNearby or TouchNames.Never;
        }

        if ( value is DragTool tool )
        {
            return IsNamedDragTool( authored, tool ) &&
                   (prefix != DragSettingNames.DrawingPrefix || tool != DragTool.Default);
        }

        if ( prefix.StartsWith( DragSettingNames.DrawingPrefix + DragSettingNames.DragTools, StringComparison.Ordinal ) &&
             name is DragSettingNames.DragColor or DragSettingNames.ShiftDragColor or DragSettingNames.CtrlDragColor or
                 DragSettingNames.CtrlShiftDragColor or DragSettingNames.TabDragColor )
        {
            return DragToolValues.IsColor( value as string );
        }

        return true;
    }

    private static bool IsNamedDragTool( JsonElement authored, DragTool tool ) => authored.ValueKind == JsonValueKind.String &&
        Enum.IsDefined( tool ) && string.Equals( authored.GetString( ), tool.ToString( ), StringComparison.OrdinalIgnoreCase );

    /// <summary>An optional section is absent from the defaults; add an empty one so its keys are read one by one, and an unknown one is reported.</summary>
    private static void SeedOptionalSection( JsonObject destination, string name, JsonTypeInfo metadata, JsonElement value )
    {
        if ( metadata.Kind == JsonTypeInfoKind.Object && destination[name] is null && value.ValueKind == JsonValueKind.Object )
        {
            destination[name] = new JsonObject( );
        }
    }

    private static void Bindings( JsonElement source, JsonObject destination, ImmutableArray<SettingsIssue>.Builder issues,
        ImmutableArray<CommandId>.Builder order )
    {
        if ( source.ValueKind != JsonValueKind.Object )
        {
            issues.Add( new( PropertyNames.Keybindings, SettingsError.InvalidValue ) );

            return;
        }

        var bindings = destination[PropertyNames.Keybindings]!.AsObject( );
        foreach ( var entry in source.EnumerateObject( ) )
        {
            if ( !BindingId( entry.Name, out var id ) ||
                 entry.Value.ValueKind != JsonValueKind.Array ||
                 entry
                     .Value.EnumerateArray( )
                     .Any( chord => chord.ValueKind != JsonValueKind.String ) )
            {
                issues.Add( new( LocalNames.Keybindings + entry.Name, SettingsError.InvalidValue ) );

                continue;
            }

            if ( bindings.ContainsKey( id.Value ) )
            {
                issues.Add( new( LocalNames.Keybindings + entry.Name, SettingsError.DuplicateKey ) );
            }
            else
            {
                order.Add( id );
            }

            bindings[id.Value] = ParseAuthoredValue( entry.Value );
        }
    }

    private static JsonNode? ParseAuthoredValue( JsonElement value ) => JsonNode.Parse( value.GetRawText( ), documentOptions: DocumentOptions );

    internal static bool BindingId( string name, out CommandId id )
    {
        if ( CommandId.TryParse( name, out id ) )
        {
            return true;
        }

        if ( !CommandSpecifications.ByName.TryGetValue( name, out var command ) )
        {
            return false;
        }

        id = command.Id;

        return true;
    }

    /// <summary>
    /// Board templates one by one: one that cannot be used, or repeats an id, is reported by its place, as "boards.templates.2", and left out;
    /// the others are kept.
    /// </summary>
    private static void Templates( JsonElement source, JsonObject destination, ImmutableArray<SettingsIssue>.Builder issues )
    {
        if ( source.ValueKind != JsonValueKind.Array )
        {
            issues.Add( new( LocalNames.BoardsTemplates, SettingsError.InvalidValue ) );

            return;
        }

        var kept = new JsonArray( );
        var ids = new HashSet<string>( StringComparer.Ordinal );
        var index = 0;
        foreach ( var element in source.EnumerateArray( ) )
        {
            var key = LocalNames.ProtocolNamesBoardsTemplates + index++;
            var fields = Template( element, key, issues );
            var template = fields is null ? null : JsonSerializer.Deserialize( fields, ConfigJson.Default.BoardTemplateConfig );
            if ( template is null || !template.IsValid )
            {
                issues.Add( new( key, SettingsError.InvalidValue ) );
            }
            else if ( !ids.Add( template.Normalize( )
                         .Id ) )
            {
                issues.Add( new( key, SettingsError.DuplicateKey ) );
            }
            else
            {
                kept.Add( ( JsonNode ) fields! );
            }
        }

        destination[PropertyNames.Templates] = kept;
    }

    /// <summary>
    /// A template's fields read as any other keys are: their names in any case, an unknown or repeated one reported and skipped, a value of
    /// the wrong kind reported and left at its default. None when it is not an object.
    /// </summary>
    private static JsonObject? Template( JsonElement element, string key, ImmutableArray<SettingsIssue>.Builder issues )
    {
        if ( element.ValueKind != JsonValueKind.Object )
        {
            return null;
        }

        var fields = JsonSerializer.SerializeToNode( new BoardTemplateConfig( ), ConfigJson.Default.BoardTemplateConfig )!.AsObject( );
        Merge( element, fields, ConfigJson.Default.BoardTemplateConfig, key + LocalNames.CurrentDirectory, issues, ImmutableArray.CreateBuilder<CommandId>( ) );

        return fields;
    }

    /// <summary>Resolve authored collection identities with the same field recovery, validation and normalization as a load.</summary>
    internal static string? ReadNamedEntryId( JsonElement element, bool renderProfile )
    {
        var issues = ImmutableArray.CreateBuilder<SettingsIssue>( );
        if ( renderProfile )
        {
            var fields = ReadProfile( element, "", issues );
            var profile = fields?.Deserialize( ConfigJson.Default.RenderProfileConfig );
            if ( profile is null || profile.Problem( ) is not null )
            {
                return null;
            }

            return profile.Normalize( ).Id;
        }

        var templateFields = Template( element, "", issues );
        var template = templateFields?.Deserialize( ConfigJson.Default.BoardTemplateConfig );
        if ( template is null || !template.IsValid )
        {
            return null;
        }

        return template.Normalize( ).Id;
    }

    internal static byte[] Write( AppConfig config )
    {
        config = config.Normalize( );
        var root = JsonSerializer.SerializeToNode( config, ConfigJson.Default.AppConfig )!.AsObject( );
        var ordered = new JsonObject( );
        foreach ( var id in config
                     .KeybindingOrder.Concat( config.Keybindings.Keys.OrderBy( id => id.Value, StringComparer.Ordinal ) )
                     .Distinct( ) )
        {
            if ( config.Keybindings.TryGetValue( id, out var chords ) )
            {
                ordered[id.Value] = new JsonArray( chords
                    .Select( chord => ( JsonNode? ) JsonValue.Create( chord ) )
                    .ToArray( ) );
            }
        }

        root[PropertyNames.Keybindings] = ordered;

        return System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( Indented ) );
    }
}

file static class LocalNames
{
    internal const string Boards = "boards.";

    internal const string BoardsTemplates = "boards.templates";

    internal const string CurrentDirectory = ".";

    internal const string Keybindings = "keybindings.";

    internal const string ProtocolNamesBoardsTemplates = "boards.templates.";

    internal const string Templates = "templates";

    internal const string SessionPathKey = "path";

    internal const string SessionPath = $"{SettingNames.Session}.{SessionPathKey}";
}
