using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class PresetsText
{
    public abstract string DeleteQuestion( string name );

    public abstract string DeletePresetName( string name );

    public abstract string DeletePaletteName( string name );

    public abstract string MoveColorLeft( string number );

    public abstract string MoveColorRight( string number );

    public abstract string RemoveColor( string number );

    public abstract string ColorName( string number );

    /// <summary>A keyed colour's tooltip: the colour and the keys that choose its slot in the overlay.</summary>
    public abstract string KeyedColor( string color, string keys );

    /// <summary>Under a palette longer than the toolbar shows, as Wayscriber's quick-colour editor warns.</summary>
    public abstract string OnlyFirstShown( int count );

    public abstract string SlotTitle( int number, string tool );

    public abstract string ClearSlotQuestion( string slot );

    public abstract string ClearSlotName( int number );

    public abstract string SlotColor( int number );

    public abstract string SlotWidth( int number );

    public abstract string SlotOpacity( int number );

    public abstract string Width( float width );

    public abstract string Percent( double fraction );

    public abstract string SlotSummary( float width, double opacity );

    public abstract string UnboundSlot( int number );

    public abstract string SaveSlot( string keys );

    public abstract string TooLong( int maximum );

    public abstract string TooManyColors( int maximum );

    public abstract string Taken( string name );

    public abstract string PaletteIssue( int number, string problem );

    public abstract string PresetIssue( int number, string problem );

    public abstract string SlotIssue( int number, string problem );

    public abstract string OneColor( int count );

    public abstract string ManyColors( int count );

    public abstract string SlotSearch( string detail );

    public abstract string SlotSearchDetail( float width, string color );

    public abstract string PresetSearch( string tool );
}

public sealed partial class EnglishPresetsText : PresetsText
{
    private string _deleteQuestion = "";

    private string _deletePresetName = "";

    private string _deletePaletteName = "";

    private string _moveColorLeft = "";

    private string _moveColorRight = "";

    private string _removeColor = "";

    private string _colorName = "";

    private string _keyedColor = "";

    private string _onlyFirstShown = "";

    private string _slotTitle = "";

    private string _clearSlotQuestion = "";

    private string _clearSlotName = "";

    private string _slotColor = "";

    private string _slotWidth = "";

    private string _slotOpacity = "";

    private string _width = "";

    private string _percent = "";

    private string _slotSummary = "";

    private string _unboundSlot = "";

    private string _saveSlot = "";

    private string _tooLong = "";

    private string _tooManyColors = "";

    private string _taken = "";

    private string _paletteIssue = "";

    private string _presetIssue = "";

    private string _slotIssue = "";

    private string _oneColor = "";

    private string _manyColors = "";

    private string _slotSearch = "";

    private string _slotSearchDetail = "";

    private string _presetSearch = "";

    private void InitializeMessages( Func<string, string> transform )
    {
        _deleteQuestion = transform( "Delete “{0}”?" );
        _deletePresetName = transform( "Delete preset {0}" );
        _deletePaletteName = transform( "Delete palette {0}" );
        _moveColorLeft = transform( "Move colour {0} left" );
        _moveColorRight = transform( "Move colour {0} right" );
        _removeColor = transform( "Remove colour {0}" );
        _colorName = transform( "Colour {0}" );
        _keyedColor = transform( "{0} · shortcut {1}" );
        _onlyFirstShown = transform( "Only the first {0} colours show on the toolbar and in the radial menu." );
        _slotTitle = transform( "Slot {0} · {1}" );
        _clearSlotQuestion = transform( "Clear {0}? The draft changes until you save." );
        _clearSlotName = transform( "Clear slot {0}" );
        _slotColor = transform( "Slot {0} colour" );
        _slotWidth = transform( "Slot {0} width" );
        _slotOpacity = transform( "Slot {0} opacity" );
        _width = transform( "{0:0.#} px" );
        _percent = transform( "{0} %" );
        _slotSummary = transform( "Width {0:0.#} px · Opacity {1} %" );
        _unboundSlot = transform( "Save preset {0} has no shortcut; assign one in Keybindings." );
        _saveSlot = transform( "In the overlay, {0} saves the current tool here." );
        _tooLong = transform( "Use at most {0} characters." );
        _tooManyColors = transform( "A palette holds at most {0} colours." );
        _taken = transform( "Another one is named “{0}”." );
        _paletteIssue = transform( "Palette {0}: {1}" );
        _presetIssue = transform( "Preset {0}: {1}" );
        _slotIssue = transform( "Slot {0}: {1}" );
        _oneColor = transform( "Quick colours · {0} colour" );
        _manyColors = transform( "Quick colours · {0} colours" );
        _slotSearch = transform( "Preset slot · {0}" );
        _slotSearchDetail = transform( "{0:0.#} px · {1}" );
        _presetSearch = transform( "Named preset · {0}" );
    }

    public override string DeleteQuestion( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _deleteQuestion, name );

    public override string DeletePresetName( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _deletePresetName, name );

    public override string DeletePaletteName( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _deletePaletteName, name );

    public override string MoveColorLeft( string number ) =>
        string.Format( CultureInfo.InvariantCulture, _moveColorLeft, number );

    public override string MoveColorRight( string number ) =>
        string.Format( CultureInfo.InvariantCulture, _moveColorRight, number );

    public override string RemoveColor( string number ) =>
        string.Format( CultureInfo.InvariantCulture, _removeColor, number );

    public override string ColorName( string number ) =>
        string.Format( CultureInfo.InvariantCulture, _colorName, number );

    public override string KeyedColor( string color, string keys ) =>
        string.Format( CultureInfo.InvariantCulture, _keyedColor, color, keys );

    public override string OnlyFirstShown( int count ) =>
        string.Format( CultureInfo.InvariantCulture, _onlyFirstShown, count );

    public override string SlotTitle( int number, string tool ) =>
        string.Format( CultureInfo.InvariantCulture, _slotTitle, number, tool );

    public override string ClearSlotQuestion( string slot ) =>
        string.Format( CultureInfo.InvariantCulture, _clearSlotQuestion, slot );

    public override string ClearSlotName( int number ) =>
        string.Format( CultureInfo.InvariantCulture, _clearSlotName, number );

    public override string SlotColor( int number ) =>
        string.Format( CultureInfo.InvariantCulture, _slotColor, number );

    public override string SlotWidth( int number ) =>
        string.Format( CultureInfo.InvariantCulture, _slotWidth, number );

    public override string SlotOpacity( int number ) =>
        string.Format( CultureInfo.InvariantCulture, _slotOpacity, number );

    public override string Width( float width ) =>
        string.Format( CultureInfo.InvariantCulture, _width, width );

    public override string Percent( double fraction ) =>
        string.Format( CultureInfo.InvariantCulture, _percent, Math.Round( fraction * PresetNames.PercentScale ) );

    public override string SlotSummary( float width, double opacity ) =>
        string.Format( CultureInfo.InvariantCulture, _slotSummary, width, Math.Round( opacity * PresetNames.PercentScale ) );

    public override string UnboundSlot( int number ) =>
        string.Format( CultureInfo.InvariantCulture, _unboundSlot, number );

    public override string SaveSlot( string keys ) =>
        string.Format( CultureInfo.InvariantCulture, _saveSlot, keys );

    public override string TooLong( int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, _tooLong, maximum );

    public override string TooManyColors( int maximum ) =>
        string.Format( CultureInfo.InvariantCulture, _tooManyColors, maximum );

    public override string Taken( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _taken, name );

    public override string PaletteIssue( int number, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _paletteIssue, number, problem );

    public override string PresetIssue( int number, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _presetIssue, number, problem );

    public override string SlotIssue( int number, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _slotIssue, number, problem );

    public override string OneColor( int count ) =>
        string.Format( CultureInfo.InvariantCulture, _oneColor, count );

    public override string ManyColors( int count ) =>
        string.Format( CultureInfo.InvariantCulture, _manyColors, count );

    public override string SlotSearch( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, _slotSearch, detail );

    public override string SlotSearchDetail( float width, string color ) =>
        string.Format( CultureInfo.InvariantCulture, _slotSearchDetail, width, color );

    public override string PresetSearch( string tool ) =>
        string.Format( CultureInfo.InvariantCulture, _presetSearch, tool );
}
