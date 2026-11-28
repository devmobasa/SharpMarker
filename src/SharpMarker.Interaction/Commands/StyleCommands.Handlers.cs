using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    /// <summary>
    /// The style commands by id. The preset slot keys, the colour keys and the note colours read their slot, colour or note colour out of
    /// the name, so each is a family.
    /// </summary>
    internal static CommandTable<StyleCommands> StyleHandlers { get; } = new(
    [
        // text
        (CommandNames.SetTextWeight, static ( styles, call ) => styles.Formatting.SetWeight( call.Value )),
        (CommandNames.ToggleTextBold, static ( styles, _ ) => styles.Formatting.ToggleBold( )),
        (CommandNames.ToggleTextItalic, static ( styles, _ ) => styles.Formatting.ToggleItalic( )),
        (CommandNames.ToggleTextHalo, static ( styles, _ ) => styles.Formatting.ToggleHalo( )),
        (CommandNames.OpenFontPicker, static ( styles, _ ) => styles.OpenFontPicker( )),
        (CommandNames.CycleFontFamily, static ( styles, _ ) => styles.CycleFontFamily( previous: false )),
        (CommandNames.CycleFontFamilyPrevious, static ( styles, _ ) => styles.CycleFontFamily( previous: true )),
        (CommandNames.IncreaseFontSize, static ( styles, _ ) => styles.StepSize( fontSize: true, increase: true )),
        (CommandNames.DecreaseFontSize, static ( styles, _ ) => styles.StepSize( fontSize: true, increase: false )),

        // strokes
        (CommandNames.IncreaseThickness, static ( styles, _ ) => styles.StepSize( fontSize: false, increase: true )),
        (CommandNames.DecreaseThickness, static ( styles, _ ) => styles.StepSize( fontSize: false, increase: false )),
        (CommandNames.IncreaseMarkerOpacity, static ( styles, _ ) => styles.StepMarkerOpacity( raise: true )),
        (CommandNames.DecreaseMarkerOpacity, static ( styles, _ ) => styles.StepMarkerOpacity( raise: false )),
        (CommandNames.IncreasePenSmoothing, static ( styles, _ ) => styles.StepSmoothing( 1 )),
        (CommandNames.DecreasePenSmoothing, static ( styles, _ ) => styles.StepSmoothing( -1 )),
        (CommandNames.IncreaseShapeRecognitionSensitivity, static ( styles, _ ) => styles.StepDetection( 1 )),
        (CommandNames.DecreaseShapeRecognitionSensitivity, static ( styles, _ ) => styles.StepDetection( -1 )),
        (CommandNames.ToggleFill, static ( styles, _ ) => styles._owner.ToolbarCommands.ToggleFill( announce: true )),
        (CommandNames.PickScreenColor, static ( styles, _ ) => styles._owner.ToolbarCommands.PickScreenColor( )),

        // redaction
        (CommandNames.CycleBlurStyle, static ( styles, _ ) => styles.CycleBlurStyle( )),
        (CommandNames.RedactionSecure, Choose( DomainTokens.DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Secure )),
        (CommandNames.RedactionBlackout, Choose( DomainTokens.DrawingPropertyNames.RedactionMode, DrawingChoices.Values.BlackOut )),
        (CommandNames.RedactionBlur, Choose( DomainTokens.DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Blur )),
        (CommandNames.RedactionPixelate, Choose( DomainTokens.DrawingPropertyNames.RedactionMode, DrawingChoices.Values.Pixelate )),
        (CommandNames.RedactionRectangle, Choose( DomainTokens.DrawingPropertyNames.RedactionArea, DrawingChoices.Values.Rectangle )),
        (CommandNames.RedactionEllipse, Choose( DomainTokens.DrawingPropertyNames.RedactionArea, DrawingChoices.Values.Ellipse )),

        // arrows
        (CommandNames.CycleArrowStyle, static ( styles, _ ) => styles.CycleArrowStyle( )),
        (CommandNames.ClearArrowLabel, static ( styles, _ ) => styles.ClearArrowLabel( )),
        (CommandNames.RestartArrowLabels, static ( styles, _ ) => styles.RestartArrowLabels( )),
        (CommandNames.ToggleNumberedArrows, static ( styles, _ ) => styles.ToggleNumberedArrows( )),
        (CommandNames.ArrowStyleStandard, Choose( DomainTokens.DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Standard )),
        (CommandNames.ArrowStylePointy, Choose( DomainTokens.DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Pointy )),
        (CommandNames.ArrowStyleCurved, Choose( DomainTokens.DrawingPropertyNames.ArrowStyle, DrawingChoices.Values.Curved )),
        (CommandNames.ArrowHeadsEnd, Choose( DomainTokens.DrawingPropertyNames.Heads, DrawingChoices.Values.End )),
        (CommandNames.ArrowHeadsStart, Choose( DomainTokens.DrawingPropertyNames.Heads, DrawingChoices.Values.Start )),
        (CommandNames.ArrowHeadsBoth, Choose( DomainTokens.DrawingPropertyNames.Heads, DrawingChoices.Values.Both )),

        // stamps and callouts
        (CommandNames.CycleStampGlyph, static ( styles, _ ) => styles.CycleStampGlyph( )),
        (CommandNames.RestartCalloutNumbers, static ( styles, _ ) => styles.RestartCalloutNumbers( )),

        // presets and palettes
        (CommandNames.ChoosePalette, static ( styles, _ ) => styles.ChoosePalette( )),
        (CommandNames.ChooseStylePreset, static ( styles, call ) => styles.ChooseStylePreset( call.Value )),
        (CommandNames.ApplyStylePreset, static ( styles, call ) => styles.ApplyStylePreset( call.Value )),
        (CommandNames.SaveStylePreset, static ( styles, _ ) => styles._owner.Chrome.SaveLibraryPrompt( palette: false )),
        (CommandNames.SavePalette, static ( styles, _ ) => styles._owner.Chrome.SaveLibraryPrompt( palette: true ))
    ],
    new CommandFamily<StyleCommands>( IsSlotCommand, static ( styles, call ) => styles.SlotCommand( call.Name ) ),
    new CommandFamily<StyleCommands>( IsColorKey, static ( styles, call ) => styles.SetKeyColor( call.Name ) ),
    new CommandFamily<StyleCommands>( IsNoteColor, static ( styles, call ) => styles.ChooseNoteColor( call.Name ) ) );

    /// <summary>A style command that no row or family takes opens the preset name prompt, as the last case of the chain before did.</summary>
    internal Outcome StyleCommand( CommandCall call ) => StyleHandlers.Run( this, call ) ?? _owner.Chrome.SaveLibraryPrompt( palette: false );

    private static bool IsSlotCommand( string name ) => PresetSlotCommands.TryParse( name, out _ );

    private static bool IsColorKey( string name ) => name.StartsWith( ProtocolNames.SetColor, StringComparison.Ordinal );

    private static Func<StyleCommands, CommandCall, Outcome> Choose( string property, string choice ) =>
        ( styles, _ ) => styles.CommitChoice( property, choice );

    /// <summary>A choice from the style menus, previewed and committed as one style edit, on the selection or for the next shapes.</summary>
    private Outcome CommitChoice( string property, string choice )
    {
        var edit = BeginStyleEdit( );
        edit?.Preview( property, new PropertyValue.Choice( choice ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }
}
