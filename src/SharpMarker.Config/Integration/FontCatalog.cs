using System.Collections.Immutable;

namespace SharpMarker.Config;

public sealed record FontFamily( string Name, bool Monospace = false, bool Chinese = false );

/// <summary>An immutable snapshot of fontconfig families, shared by configuration validation and the picker.</summary>
public sealed class FontCatalog
{
    /// <summary>An unknown font's issue key is this prefix and the font's index in drawing.fontCycle.</summary>
    public const string FontCycleIssuePrefix = "drawing.fontCycle.";

    public FontCatalog( IEnumerable<FontFamily> families, string? error = null, FontCatalogIssue? issue = null )
    {
        Failure = issue;
        Error = issue?.Diagnostic ?? error;
        Families =
        [
            .. families
                .Concat( [new( FontNames.Sans ), new( "Serif" ), new( "Monospace", true )] )
                .Where( family => !string.IsNullOrWhiteSpace( family.Name ) )
                .Select( family => family with { Name = family.Name.Trim( ) } )
                .GroupBy( family => family.Name, StringComparer.OrdinalIgnoreCase )
                .Select( group => new FontFamily( group.First( )
                    .Name, group.Any( family => family.Monospace ), group.Any( family => family.Chinese ) ) )
                .OrderBy( family => family.Name, StringComparer.OrdinalIgnoreCase )
        ];
    }

    public ImmutableArray<FontFamily> Families { get; }

    public string? Error { get; }

    public FontCatalogIssue? Failure { get; }

    public string? Find( string family ) => Families.FirstOrDefault( item => item.Name.Equals( family.Trim( ), StringComparison.OrdinalIgnoreCase ) )?.Name;

    public ImmutableArray<FontFamily> Filter( string query, bool monospace = false, bool chinese = false )
    {
        var words = query.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

        return
        [
            .. Families.Where( family =>
                (!monospace || family.Monospace) && (!chinese || family.Chinese) &&
                words.All( word => family.Name.Contains( word, StringComparison.OrdinalIgnoreCase ) ) )
        ];
    }

    /// <summary>Unknown names stay authored: a session moved to another machine can regain its fonts there.</summary>
    public ImmutableArray<SettingsIssue> Validate( DrawingConfig drawing )
    {
        if ( Error is not null )
        {
            return [new( LocalNames.DrawingFontFamily, SettingsError.FontCatalogUnavailable )];
        }

        var issues = ImmutableArray.CreateBuilder<SettingsIssue>( );
        if ( Find( ConfigValues.Text( drawing.FontFamily, FontNames.Sans ) ) is null )
        {
            issues.Add( new( LocalNames.DrawingFontFamily, SettingsError.UnknownFont ) );
        }

        var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
        for ( var index = 0; index < drawing.FontCycle.Length; index++ )
        {
            var family = drawing.FontCycle[index];
            if ( !string.IsNullOrWhiteSpace( family ) && seen.Add( family.Trim( ) ) && Find( family ) is null )
            {
                issues.Add( new( FontCycleIssuePrefix + index, SettingsError.UnknownFont ) );
            }
        }

        return issues.ToImmutable( );
    }

    public ImmutableArray<SettingsIssue> Validate( PresentationConfig overlay )
    {
        var issues = ImmutableArray.CreateBuilder<SettingsIssue>( );
        AddChromeFontIssue( issues, StatusBarNames.FontFamilyKey, overlay.StatusBarFontFamily );
        AddChromeFontIssue( issues, ZoomPillNames.FontFamilyKey, overlay.ZoomPillFontFamily );

        return issues.ToImmutable( );
    }

    private void AddChromeFontIssue( ImmutableArray<SettingsIssue>.Builder issues, string key, string? family )
    {
        if ( family is null )
        {
            return;
        }

        if ( Error is not null || Find( family ) is null )
        {
            issues.Add( new( TokenNames.Overlay + "." + key, Error is null ? SettingsError.UnknownFont : SettingsError.FontCatalogUnavailable ) );
        }
    }

    public ConfigLoadResult Validate( ConfigLoadResult loaded ) => loaded with
    {
        Issues = loaded
            .Issues.Where( issue => issue.Error is not (SettingsError.UnknownFont or SettingsError.FontCatalogUnavailable) )
            .Concat( Validate( loaded.AuthoredConfig?.Drawing ?? loaded.Config.Drawing )
                .Concat( Validate( loaded.Config.Overlay ) )
                .Select( issue => new ConfigIssue( loaded.ReadPath ?? loaded.WritePath, issue.Error, issue.Key ) ) )
            .ToImmutableArray( )
    };
}

file static class LocalNames
{
    internal const string DrawingFontFamily = "drawing.fontFamily";
}
