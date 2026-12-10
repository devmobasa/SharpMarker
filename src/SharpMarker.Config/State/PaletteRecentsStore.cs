using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

public sealed record PaletteRecents( ImmutableArray<string> Commands, ImmutableArray<string> Pages )
{
    public const int CommandLimit = 5;

    public const int PageLimit = 8;

    public static PaletteRecents Empty { get; } = new( [], [] );

    public PaletteRecents Normalize( ) => new( KnownCommands( Commands ), KnownPageIds( Pages ) );

    private static ImmutableArray<string> KnownCommands( ImmutableArray<string> commands ) =>
    [
        .. (commands.IsDefault ? [] : commands)
            .Where( IsPaletteCommand )
            .Distinct( StringComparer.Ordinal )
            .Take( CommandLimit )
    ];

    private static bool IsPaletteCommand( string name ) =>
        CommandId.TryParse( name, out var id ) &&
        CommandSpecifications.ById.TryGetValue( id, out var command ) &&
        command.Id.Value == name &&
        command.Exposure.HasFlag( CommandVisibility.Palette );

    private static ImmutableArray<string> KnownPageIds( ImmutableArray<string> pages ) =>
    [
        .. (pages.IsDefault ? [] : pages)
            .Where( page => Guid.TryParse( page, out var id ) && id != Guid.Empty )
            .Select( page => Guid.Parse( page ).ToString( ) )
            .Distinct( StringComparer.Ordinal )
    ];
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true )]
[JsonSerializable( typeof( PaletteRecents ) )]
internal partial class PaletteRecentsJson : JsonSerializerContext;

/// <summary>The palette's remembered command and page ids, stored with the other profile state.</summary>
public sealed class PaletteRecentsStore( AppPaths paths )
{
    private const long MaximumRecentsKiB = 64;

    private readonly SettingsFile<PaletteRecents> _file = new( paths.PaletteRecents, PaletteRecentsJson.Default.PaletteRecents,
        recents => recents.Normalize( ), FileOperations.Durable, MaximumRecentsKiB * 1024 );

    public PaletteRecents Load( ) => _file.Read( ).Value ?? PaletteRecents.Empty;

    public SettingsReadResult<PaletteRecents> Read( ) => _file.Read( );

    public SettingsWriteResult Save( PaletteRecents recents )
    {
        var saved = _file.Save( recents );
        if ( saved.Error != SettingsError.Conflict )
        {
            return saved;
        }

        return _file.Save( recents, _file.CaptureVersion( ) );
    }
}
