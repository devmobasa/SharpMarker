using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The style library as the overlay uses it: the named presets, the numbered preset slots and the palettes, which preset and palette are
/// chosen, and the tools a chosen preset replaced, which choosing it again gives back. A chosen preset and the tools it replaced are kept
/// and forgotten together; a library installed from outside keeps the chosen palette by its name, else in range, and forgets a chosen
/// preset it no longer has.
/// </summary>
public sealed class StyleLibraryState
{
    private ImmutableArray<ToolPreset> _presets = BuiltInStyles.Presets;

    public ImmutableArray<ToolPreset> Presets
    {
        get => _presets;
        private set => Change( ref _presets, value );
    }

    private ImmutableArray<PresetSlot?> _presetSlots = Domain.PresetSlots.Empty;

    public ImmutableArray<PresetSlot?> PresetSlots
    {
        get => _presetSlots;
        private set => Change( ref _presetSlots, value );
    }

    private ImmutableArray<ColorPalette> _palettes = BuiltInStyles.Palettes;

    public ImmutableArray<ColorPalette> Palettes
    {
        get => _palettes;
        private set => Change( ref _palettes, value );
    }

    private Guid? _chosenPreset;

    public Guid? ChosenPreset
    {
        get => _chosenPreset;
        private set => Change( ref _chosenPreset, value );
    }

    private int _chosenPalette;

    public int ChosenPalette
    {
        get => _chosenPalette;
        private set => Change( ref _chosenPalette, value );
    }

    /// <summary>The tools before the chosen preset, which choosing it again gives back; null while none is chosen. Nothing shows it.</summary>
    internal ToolSettings? BeforePreset { get; private set; }

    private bool _presetToasts;

    /// <summary>Choosing a preset says so in a notice, as the toolbar's preference asks.</summary>
    public bool PresetToasts
    {
        get => _presetToasts;
        internal set => Change( ref _presetToasts, value );
    }

    /// <summary>How many times what the library shows changed: a preset, slot or palette, the chosen preset or palette, or the preference.</summary>
    internal long Revision { get; private set; }

    /// <summary>
    /// Installs the style library, at startup or when it changes mid-session. A chosen named preset that is gone is forgotten with the
    /// tools it would restore. The chosen palette stays the one it was, found again by its name; when it is gone, its place is kept in
    /// range.
    /// </summary>
    internal void Install( ImmutableArray<ToolPreset> presets, ImmutableArray<ColorPalette> palettes, ImmutableArray<PresetSlot?> slots )
    {
        var palette = ChosenPaletteName;
        Presets = presets;
        Palettes = palettes;
        PresetSlots = slots.IsDefault ? Domain.PresetSlots.Empty : slots;

        var found = PaletteNamed( palette );
        if ( found >= 0 )
        {
            ChosenPalette = found;
        }
        else
        {
            ChosenPalette = Math.Clamp( ChosenPalette, 0, Math.Max( 0, palettes.Length - 1 ) );
        }

        ForgetMissingPreset( );
    }

    private void ForgetMissingPreset( )
    {
        if ( ChosenPreset is { } chosen && Presets.All( preset => preset.Id != chosen ) )
        {
            ForgetPreset( );
        }
    }

    /// <summary>The preset <paramref name="id"/> is chosen over <paramref name="tools"/>, unless a preset chosen before already keeps them.</summary>
    internal void ChoosePreset( Guid id, ToolSettings tools )
    {
        BeforePreset ??= tools;
        ChosenPreset = id;
    }

    /// <summary>
    /// The preset that was chosen before the drawing was set aside is chosen again, or none, with the tools from before it. A preset that the
    /// library no longer has is forgotten, as <see cref="Install"/> does.
    /// </summary>
    internal void GiveBackPreset( Guid? chosen, ToolSettings? before )
    {
        BeforePreset = before;
        ChosenPreset = chosen;
        ForgetMissingPreset( );
    }

    /// <summary>No preset is chosen any more, and the tools it replaced are not given back.</summary>
    internal void ForgetPreset( )
    {
        ChosenPreset = null;
        BeforePreset = null;
    }

    internal void ChoosePalette( int index ) => ChosenPalette = index;

    /// <summary>Keeps <paramref name="preset"/> under its name, after the others, in place of one of the same name.</summary>
    internal void Keep( ToolPreset preset ) => Presets = [.. Presets.Where( existing => existing.Name != preset.Name ), preset];

    /// <summary>
    /// Keeps <paramref name="palette"/> under its name, after the others, in place of one of the same name. The chosen palette stays the one
    /// it was, found again by its name, which is the kept one when that took its place.
    /// </summary>
    internal void Keep( ColorPalette palette )
    {
        var chosen = ChosenPaletteName;
        Palettes = [.. Palettes.Where( existing => existing.Name != palette.Name ), palette];
        ChosenPalette = Math.Max( 0, PaletteNamed( chosen ) );
    }

    /// <summary>The name of the chosen palette, or null while the list has none at its place.</summary>
    private string? ChosenPaletteName => ChosenPalette < Palettes.Length ? Palettes[ChosenPalette].Name : null;

    /// <summary>Where the palette called <paramref name="name"/> is in the list, or -1 when there is none.</summary>
    private int PaletteNamed( string? name )
    {
        for ( var index = 0; index < Palettes.Length; index++ )
        {
            if ( Palettes[index].Name == name )
            {
                return index;
            }
        }

        return -1;
    }

    internal void SetSlot( int index, PresetSlot? slot ) => PresetSlots = PresetSlots.SetItem( index, slot );

    /// <summary>The effect that saves the library as it is now.</summary>
    internal SaveStyleLibrary Save( ) => new( Presets, Palettes, PresetSlots );

    /// <summary>One colour of one palette changes, as the swatch's picker shows it live.</summary>
    internal void Recolor( int palette, int index, Rgba color )
    {
        var recolored = Palettes[palette];
        Palettes = Palettes.SetItem( palette, recolored with { Colors = recolored.Colors.SetItem( index, color ) } );
    }

    /// <summary>The palettes go back to what they were, as the swatch's picker reverts.</summary>
    internal void Restore( ImmutableArray<ColorPalette> palettes ) => Palettes = palettes;

    /// <summary>Keeps <paramref name="value"/>, counting a change in <see cref="Revision"/> when it differs from the one kept.</summary>
    private void Change<T>( ref T field, T value )
    {
        if ( !EqualityComparer<T>.Default.Equals( field, value ) )
        {
            Revision++;
        }

        field = value;
    }
}
