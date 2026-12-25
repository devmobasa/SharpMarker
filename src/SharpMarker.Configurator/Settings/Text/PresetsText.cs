using System.Globalization;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// Captions, actions and messages for preset, slot, palette and balanced-palette editors, with one instance for each language. A property
/// whose name ends in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class PresetsText
{
    public required string Label { get; init; }

    public required string QuickColors { get; init; }

    public required string QuickColorsHelp { get; init; }

    public required string AddPalette { get; init; }

    public required string AddBuiltInPalette { get; init; }

    public required string RestorePalettes { get; init; }

    public required string Restore { get; init; }

    public required string RestoreQuestion { get; init; }

    public required string Slots { get; init; }

    public required string SlotsHelp { get; init; }

    public required string NamedPresets { get; init; }

    public required string NamedPresetsHelp { get; init; }

    public required string ResetPage { get; init; }

    public required string PresetName { get; init; }

    public required string Delete { get; init; }

    public required string DeletePresetHelp { get; init; }

    public required string KeepPreset { get; init; }

    public required string MovePresetUp { get; init; }

    public required string MovePresetDown { get; init; }

    public required string PaletteName { get; init; }

    public required string DeletePalette { get; init; }

    public required string DeletePaletteHelp { get; init; }

    public required string KeepPalette { get; init; }

    public required string DeleteUnnamedPalette { get; init; }

    public required string AddColor { get; init; }

    public required string Color { get; init; }

    public required string WidthLabel { get; init; }

    public required string OpacityLabel { get; init; }

    public required string Clear { get; init; }

    public required string Empty { get; init; }

    public required string NoPalette { get; init; }

    public required string NoPreset { get; init; }

    public required string NeedsName { get; init; }

    public required string NeedsColor { get; init; }

    public required string NoControls { get; init; }

    public required string NothingSaved { get; init; }

    public required string PaletteKeywords { get; init; }

    public required string SlotCaption { get; init; }

    public required string PresetCaption { get; init; }

    public required string BalancedPalette { get; init; }

    public required string BalancedPaletteTitle { get; init; }

    public required string BalancedPaletteHelp { get; init; }

    public required string ColorCount { get; init; }

    public required string ReadsOn { get; init; }

    public required string AddBalancedPalette { get; init; }

    public required string HardToSeeOnWhiteboard { get; init; }

    public required string HardToSeeOnBlackboard { get; init; }

    public required string LightBoards { get; init; }

    public required string DarkBoards { get; init; }

    public required string BothBoards { get; init; }

    public required string BalancedPaletteNameFormat { get; init; }

    public required string ChipWarningFormat { get; init; }

    public required string DeleteQuestionFormat { get; init; }

    public required string DeletePresetNameFormat { get; init; }

    public required string DeletePaletteNameFormat { get; init; }

    public required string MoveColorLeftFormat { get; init; }

    public required string MoveColorRightFormat { get; init; }

    public required string RemoveColorFormat { get; init; }

    public required string ColorNameFormat { get; init; }

    public required string KeyedColorFormat { get; init; }

    public required string OnlyFirstShownFormat { get; init; }

    public required string SlotTitleFormat { get; init; }

    public required string ClearSlotQuestionFormat { get; init; }

    public required string ClearSlotNameFormat { get; init; }

    public required string SlotColorFormat { get; init; }

    public required string SlotWidthFormat { get; init; }

    public required string SlotOpacityFormat { get; init; }

    public required string WidthFormat { get; init; }

    public required string PercentFormat { get; init; }

    public required string SlotSummaryFormat { get; init; }

    public required string UnboundSlotFormat { get; init; }

    public required string SaveSlotFormat { get; init; }

    public required string TooLongFormat { get; init; }

    public required string TooManyColorsFormat { get; init; }

    public required string TakenFormat { get; init; }

    public required string PaletteIssueFormat { get; init; }

    public required string PresetIssueFormat { get; init; }

    public required string SlotIssueFormat { get; init; }

    public required string OneColorFormat { get; init; }

    public required string ManyColorsFormat { get; init; }

    public required string SlotSearchFormat { get; init; }

    public required string SlotSearchDetailFormat { get; init; }

    public required string PresetSearchFormat { get; init; }

    public required IReadOnlyDictionary<Tool, string> Tools { get; init; }

    public required string AlternativeKeysSeparator { get; init; }

    /// <summary>The boards a balanced palette is for, as its choice and in the new palette's name.</summary>
    public string BoardTone( BoardTone tone ) => tone switch
    {
        Domain.BoardTone.Light => LightBoards,
        Domain.BoardTone.Dark => DarkBoards,
        _ => BothBoards
    };

    /// <summary>A new balanced palette's name, such as "Balanced · light boards".</summary>
    public string BalancedPaletteName( BoardTone tone ) =>
        string.Format( CultureInfo.InvariantCulture, BalancedPaletteNameFormat, BoardTone( tone ) );

    /// <summary>A palette chip's tooltip: its hex, then why it is hard to see.</summary>
    public string ChipWarning( string hex, string warning ) => string.Format( CultureInfo.InvariantCulture, ChipWarningFormat, hex, warning );

    public string DeleteQuestion( string name ) => string.Format( CultureInfo.InvariantCulture, DeleteQuestionFormat, name );

    public string DeletePresetName( string name ) => string.Format( CultureInfo.InvariantCulture, DeletePresetNameFormat, name );

    public string DeletePaletteName( string name ) => string.Format( CultureInfo.InvariantCulture, DeletePaletteNameFormat, name );

    public string MoveColorLeft( string number ) => string.Format( CultureInfo.InvariantCulture, MoveColorLeftFormat, number );

    public string MoveColorRight( string number ) => string.Format( CultureInfo.InvariantCulture, MoveColorRightFormat, number );

    public string RemoveColor( string number ) => string.Format( CultureInfo.InvariantCulture, RemoveColorFormat, number );

    public string ColorName( string number ) => string.Format( CultureInfo.InvariantCulture, ColorNameFormat, number );

    /// <summary>A keyed colour's tooltip: the colour and the keys that choose its slot in the overlay.</summary>
    public string KeyedColor( string color, string keys ) => string.Format( CultureInfo.InvariantCulture, KeyedColorFormat, color, keys );

    /// <summary>Under a palette longer than the toolbar shows, as Wayscriber's quick-colour editor warns.</summary>
    public string OnlyFirstShown( int count ) => string.Format( CultureInfo.InvariantCulture, OnlyFirstShownFormat, count );

    public string SlotTitle( int number, string tool ) => string.Format( CultureInfo.InvariantCulture, SlotTitleFormat, number, tool );

    public string ClearSlotQuestion( string slot ) => string.Format( CultureInfo.InvariantCulture, ClearSlotQuestionFormat, slot );

    public string ClearSlotName( int number ) => string.Format( CultureInfo.InvariantCulture, ClearSlotNameFormat, number );

    public string SlotColor( int number ) => string.Format( CultureInfo.InvariantCulture, SlotColorFormat, number );

    public string SlotWidth( int number ) => string.Format( CultureInfo.InvariantCulture, SlotWidthFormat, number );

    public string SlotOpacity( int number ) => string.Format( CultureInfo.InvariantCulture, SlotOpacityFormat, number );

    public string Width( float width ) => string.Format( CultureInfo.InvariantCulture, WidthFormat, width );

    public string Percent( double fraction ) =>
        string.Format( CultureInfo.InvariantCulture, PercentFormat, Math.Round( fraction * PresetNames.PercentScale ) );

    public string SlotSummary( float width, double opacity ) =>
        string.Format( CultureInfo.InvariantCulture, SlotSummaryFormat, width, Math.Round( opacity * PresetNames.PercentScale ) );

    public string UnboundSlot( int number ) => string.Format( CultureInfo.InvariantCulture, UnboundSlotFormat, number );

    public string SaveSlot( string keys ) => string.Format( CultureInfo.InvariantCulture, SaveSlotFormat, keys );

    public string TooLong( int maximum ) => string.Format( CultureInfo.InvariantCulture, TooLongFormat, maximum );

    public string TooManyColors( int maximum ) => string.Format( CultureInfo.InvariantCulture, TooManyColorsFormat, maximum );

    public string Taken( string name ) => string.Format( CultureInfo.InvariantCulture, TakenFormat, name );

    public string PaletteIssue( int number, string problem ) => string.Format( CultureInfo.InvariantCulture, PaletteIssueFormat, number, problem );

    public string PresetIssue( int number, string problem ) => string.Format( CultureInfo.InvariantCulture, PresetIssueFormat, number, problem );

    public string SlotIssue( int number, string problem ) => string.Format( CultureInfo.InvariantCulture, SlotIssueFormat, number, problem );

    public string OneColor( int count ) => string.Format( CultureInfo.InvariantCulture, OneColorFormat, count );

    public string ManyColors( int count ) => string.Format( CultureInfo.InvariantCulture, ManyColorsFormat, count );

    public string SlotSearch( string detail ) => string.Format( CultureInfo.InvariantCulture, SlotSearchFormat, detail );

    public string SlotSearchDetail( float width, string color ) => string.Format( CultureInfo.InvariantCulture, SlotSearchDetailFormat, width, color );

    public string PresetSearch( string tool ) => string.Format( CultureInfo.InvariantCulture, PresetSearchFormat, tool );

    public string AlternativeKeys( IEnumerable<string> keys ) => string.Join( AlternativeKeysSeparator, keys );

    public string Slot( int index, PresetSlot? slot ) => SlotTitle( index + 1, slot is null ? Empty : Tools[slot.Tool] );

    public string PaletteDescription( int count ) => count == 1 ? OneColor( count ) : ManyColors( count );

    internal string Problem( PresetIssue issue, DocumentText documents ) => issue.Kind switch
    {
        PresetProblem.NoPalette => NoPalette,
        PresetProblem.NoPreset => NoPreset,
        PresetProblem.NeedsName => NeedsName,
        PresetProblem.NeedsColor => NeedsColor,
        PresetProblem.NoControls => NoControls,
        PresetProblem.TooLong => TooLong( StyleLibraryLimits.MaximumNameLength ),
        PresetProblem.TooManyColors => TooManyColors( StyleLibraryLimits.MaximumColors ),
        PresetProblem.Taken => Taken( issue.Name ?? "" ),
        PresetProblem.InvalidLibrary => LibraryProblem( issue.LibraryProblem!, documents ),
        _ => throw new ArgumentOutOfRangeException( nameof( issue ) )
    };

    internal string Describe( PresetIssue issue, DocumentText documents )
    {
        var problem = Problem( issue, documents );

        return issue.Target switch
        {
            PresetIssueTarget.Palette => PaletteIssue( issue.Index + 1, problem ),
            PresetIssueTarget.Preset => PresetIssue( issue.Index + 1, problem ),
            PresetIssueTarget.Slot => SlotIssue( issue.Index + 1, problem ),
            _ => problem
        };
    }

    private static string LibraryProblem( StyleLibraryProblem problem, DocumentText documents ) =>
        documents.ValidationProblem( problem.Kind, problem.ExpectedSlots );
}
