using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Styles;

public sealed record StyleLibrary( int SchemaVersion, ImmutableArray<ToolPreset> Presets, ImmutableArray<ColorPalette> Palettes )
{
    public const int CurrentSchemaVersion = 3;

    public const int UnlabelledSchemaVersion = 2;

    public ImmutableArray<PresetSlot?> Slots { get; init; }

    public static StyleLibrary BuiltIns => new( CurrentSchemaVersion, BuiltInStyles.Presets, BuiltInStyles.Palettes ) { Slots = PresetSlots.Empty };
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true, RespectNullableAnnotations = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( StyleLibrary ) )]
public partial class StyleLibraryJson : JsonSerializerContext;

/// <summary>Atomic settings publication, stable locking and stale-write guards are shared with configuration.</summary>
public sealed partial class StyleLibraryStore
{
    private readonly SettingsFile<StyleLibrary> _file;

    public StyleLibraryStore( string path, FileOperations? files = null )
    {
        WritePath = System.IO.Path.GetFullPath( path );
        _file = new( path, StyleLibrarySerialization.TypeInfo, Validate, files ?? FileOperations.Durable, StorageLimits.StyleLibraryBytes,
            maximumSchemaVersion: StyleLibrary.CurrentSchemaVersion );
    }

    public string WritePath { get; }

    public SettingsReadResult<StyleLibrary> Load( )
    {
        var read = _file.Read( );

        return read.Value is null ? read with { Value = StyleLibrary.BuiltIns } : read;
    }

    public SettingsWriteResult Save( StyleLibrary library, SettingsVersion? expected = null ) => _file.Save( library, expected );

    /// <summary>Why <paramref name="library"/> would be refused on save, or <see langword="null"/> when it is acceptable.</summary>
    public static StyleLibraryProblem? Problem( StyleLibrary library )
    {
        try
        {
            _ = Validate( library );

            return null;
        }
        catch ( StyleLibraryValidationException error )
        {
            return error.Problem;
        }
        catch ( ArgumentException error )
        {
            var kind = error.ParamName == nameof( ToolSettings.Polygon )
                ? DocumentValidationKind.InvalidPolygonDefaults
                : DocumentValidationKind.InvalidToolSnapshot;

            return new( kind );
        }
    }

    private static StyleLibrary Validate( StyleLibrary library )
    {
        if ( library.SchemaVersion is not (StyleLibrary.UnlabelledSchemaVersion or StyleLibrary.CurrentSchemaVersion) ||
             library.Presets.IsDefaultOrEmpty ||
             library.Palettes.IsDefaultOrEmpty ||
             library.Presets.Length > StyleLibraryLimits.MaximumPresets ||
             library.Palettes.Length > StyleLibraryLimits.MaximumPalettes )
        {
            throw new StyleLibraryValidationException( new( DocumentValidationKind.UnsupportedLibrary ), "Unsupported or empty style library." );
        }

        ValidateSlots( library.Slots );

        var ids = new HashSet<Guid>( );
        var names = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var preset in library.Presets )
        {
            if ( preset is null ||
                 preset.Id == Guid.Empty ||
                 !ids.Add( preset.Id ) ||
                 !Name( preset.Name ) ||
                 !names.Add( preset.Name ) ||
                 !Enum.IsDefined( preset.Tool ) ||
                 !ValidStyle( preset.Style, preset.Text ) )
            {
                throw new StyleLibraryValidationException( new( DocumentValidationKind.InvalidPreset ), "Invalid style preset." );
            }
        }

        names.Clear( );
        foreach ( var palette in library.Palettes )
        {
            if ( palette is null ||
                 !Name( palette.Name ) ||
                 !names.Add( palette.Name ) ||
                 palette.Colors.IsDefaultOrEmpty ||
                 palette.Colors.Length > StyleLibraryLimits.MaximumColors )
            {
                throw new StyleLibraryValidationException( new( DocumentValidationKind.InvalidPalette ), "Invalid colour palette." );
            }

            ValidateLabels( palette );
        }

        return StyleLibrarySerialization.WithWrittenSchema( library );
    }

    private static void ValidateSlots( ImmutableArray<PresetSlot?> slots )
    {
        if ( slots.IsDefault || slots.Length != PresetSlots.Count )
        {
            throw new StyleLibraryValidationException( new( DocumentValidationKind.SlotCount, PresetSlots.Count ),
                $"A style library needs {PresetSlots.Count} preset slots." );
        }

        foreach ( var slot in slots )
        {
            if ( slot is null )
            {
                continue;
            }

            if ( !ValidSlot( slot ) )
            {
                throw new StyleLibraryValidationException( new( DocumentValidationKind.InvalidSlot ), "Invalid preset slot." );
            }

            // Use the drawing model's validation for polygon defaults and the applicable text range too.
            var tools = ToolSettings.Create( text: slot.Text );
            _ = tools with { Polygon = slot.Polygon ?? tools.Polygon };
            _ = ToolSettings.FromSnapshot( slot.Tool, tools.Styles, slot.Text, tools.MinThickness, tools.MaxThickness, slot.SmoothingPasses );
        }
    }

    private static bool ValidSlot( PresetSlot slot ) => Enum.IsDefined( slot.Tool ) &&
                                                       ValidStyle( slot.Style, slot.Text ) &&
                                                       slot.Style.Width > 0 &&
                                                       slot.SmoothingPasses is >= 0 and <= PresetSlots.MaximumSmoothingPasses &&
                                                       slot.RecognitionSensitivity is null or (>= 0 and <= PresetSlots.MaximumRecognitionSensitivity) &&
                                                       (slot.Arrow is null || slot.Arrow.IsValid( )) &&
                                                       (slot.Redaction is null || slot.Redaction.IsValid( ));

    private static bool ValidStyle( Style? style, TextStyle? text ) => style is not null &&
                                                                       text is not null &&
                                                                       Name( text.Family, 128 ) &&
                                                                       float.IsFinite( text.Size ) &&
                                                                       text.Size is >= 4 and <= 512 &&
                                                                       float.IsFinite( style.Width ) &&
                                                                       style.Width is >= 0 and <= 1024 &&
                                                                       Enum.IsDefined( style.Cap ) &&
                                                                       Enum.IsDefined( style.Join ) &&
                                                                       Enum.IsDefined( text.Align ) &&
                                                                       text.Weight is >= 100 and <= 1000;

    private static bool Name( string? value, int maximum = StyleLibraryLimits.MaximumNameLength ) =>
        !string.IsNullOrWhiteSpace( value ) && value.Length <= maximum && !value.Any( char.IsControl );
}
