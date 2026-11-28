using SharpMarker.Domain;

namespace SharpMarker.Configurator;

public abstract partial class PresetsText
{
    public abstract IReadOnlyDictionary<Tool, string> Tools { get; }

    public abstract string AlternativeKeys( IEnumerable<string> keys );

    public string Slot( int index, PresetSlot? slot ) => SlotTitle( index + 1, slot is null ? Empty : Tools[slot.Tool] );

    public string PaletteDescription( int count ) => count == 1 ? OneColor( count ) : ManyColors( count );
}

public sealed partial class EnglishPresetsText : PresetsText
{
    private string _alternativeKeys = "";

    public override IReadOnlyDictionary<Tool, string> Tools { get; }

    public override string AlternativeKeys( IEnumerable<string> keys ) => string.Join( _alternativeKeys, keys );
}
