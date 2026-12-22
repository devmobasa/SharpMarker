using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>What a problem in the style library belongs to, which says which card shows it.</summary>
internal enum PresetIssueTarget
{
    /// <summary>The library as a whole, such as having no palette at all.</summary>
    Library,

    Palette,

    Preset,

    Slot
}

/// <summary>A problem that would make the style library be refused on save, and the card it belongs to.</summary>
/// <param name="Target">What the problem belongs to.</param>
/// <param name="Index">The palette, preset or slot, counting from zero.</param>
internal sealed record PresetIssue( PresetIssueTarget Target, int Index, PresetProblem Kind, string? Name = null )
{
    internal StyleLibraryProblem? LibraryProblem { get; init; }

    /// <summary>What the page's Reveal takes to show the card; a problem of the library as a whole shows above the palettes' buttons.</summary>
    internal string Key => Target switch
    {
        PresetIssueTarget.Palette => PresetsNames.Key( PresetsNames.PalettePrefix, Index ),
        PresetIssueTarget.Slot => PresetsNames.Key( PresetsNames.SlotPrefix, Index ),
        PresetIssueTarget.Preset => PresetsNames.Key( PresetsNames.PresetPrefix, Index ),
        _ => PresetsNames.AddBuiltInPalette
    };
}

internal enum PresetProblem
{
    NoPalette, NoPreset, NeedsName, NeedsColor, NoControls, TooLong, TooManyColors, Taken, InvalidLibrary
}

/// <summary>
/// Finds the problems in an edited style library by card, with the words the page shows, before the store would refuse the save with
/// its single general message. What the store refuses and this misses is reported as a problem of the library, so Save never goes ahead
/// on a library the store would refuse.
/// </summary>
internal static class PresetsValidation
{
    /// <summary>The problems of <paramref name="library"/>; empty when the store accepts it.</summary>
    internal static ImmutableArray<PresetIssue> Diagnose( StyleLibrary library )
    {
        var issues = ImmutableArray.CreateBuilder<PresetIssue>( );
        if ( library.Palettes.IsDefaultOrEmpty )
        {
            issues.Add( new PresetIssue( PresetIssueTarget.Library, 0, PresetProblem.NoPalette ) );
        }
        else
        {
            AddPaletteIssues( library, issues );
        }

        AddPresetIssues( library, issues );
        if ( issues.Count == 0 && StyleLibraryStore.Problem( library ) is { } problem )
        {
            issues.Add( new PresetIssue( PresetIssueTarget.Library, 0, PresetProblem.InvalidLibrary ) { LibraryProblem = problem } );
        }

        return issues.ToImmutable( );
    }

    private static void AddPaletteIssues( StyleLibrary library, ImmutableArray<PresetIssue>.Builder issues )
    {
        var names = library
            .Palettes.Select( palette => palette.Name )
            .ToArray( );

        for ( var index = 0; index < library.Palettes.Length; index++ )
        {
            var palette = library.Palettes[index];
            AddNameIssue( PresetIssueTarget.Palette, index, names, issues );
            if ( palette.Colors.IsDefaultOrEmpty )
            {
                issues.Add( new PresetIssue( PresetIssueTarget.Palette, index, PresetProblem.NeedsColor ) );
            }
            else if ( palette.Colors.Length > StyleLibraryLimits.MaximumColors )
            {
                issues.Add( new PresetIssue( PresetIssueTarget.Palette, index, PresetProblem.TooManyColors ) );
            }
        }
    }

    private static void AddPresetIssues( StyleLibrary library, ImmutableArray<PresetIssue>.Builder issues )
    {
        if ( library.Presets.IsDefaultOrEmpty )
        {
            issues.Add( new PresetIssue( PresetIssueTarget.Library, 0, PresetProblem.NoPreset ) );

            return;
        }

        var names = library
            .Presets.Select( preset => preset.Name )
            .ToArray( );

        for ( var index = 0; index < names.Length; index++ )
        {
            AddNameIssue( PresetIssueTarget.Preset, index, names, issues );
        }
    }

    /// <summary>The name rules the store applies: not empty, short, without control characters, and not another one's.</summary>
    private static void AddNameIssue( PresetIssueTarget target, int index, string[] names, ImmutableArray<PresetIssue>.Builder issues )
    {
        var name = names[index];
        if ( string.IsNullOrWhiteSpace( name ) )
        {
            issues.Add( new PresetIssue( target, index, PresetProblem.NeedsName ) );
        }
        else if ( name.Length > StyleLibraryLimits.MaximumNameLength )
        {
            issues.Add( new PresetIssue( target, index, PresetProblem.TooLong ) );
        }
        else if ( name.Any( char.IsControl ) )
        {
            issues.Add( new PresetIssue( target, index, PresetProblem.NoControls ) );
        }
        else if ( names.Count( other => other == name ) > 1 )
        {
            issues.Add( new PresetIssue( target, index, PresetProblem.Taken, name ) );
        }
    }
}
