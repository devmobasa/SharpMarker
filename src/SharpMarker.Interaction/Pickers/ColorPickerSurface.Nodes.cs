using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using PropertyNames = SharpMarker.Interaction.Names.PropertyNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// The colour picker's display nodes. The actions, recent colours, footer and captions are laid out once for a size, palette and
/// language and kept; a drag replaces only the picker's own visual, the hex field and, while the colour is hard to see, the hint.
/// </summary>
internal sealed partial class ColorPickerSurface
{
    /// <summary>The recent colours the picker shows, one row of them.</summary>
    private const int RecentShown = 9;

    private Rect2 _nodeBounds;

    private string? _nodeLanguage;

    private bool _nodeUpward;

    private ColorPalette? _labelledPalette;

    private ImmutableArray<Rgba> _shownPalette;

    private ImmutableArray<Rgba> _shownRecents;

    private PickerLabels _labels = PickerLabels.Empty;

    private readonly List<DisplayNode> _staticNodes = [];

    private readonly List<DisplayNode> _paletteNodes = [];

    private DisplayNode? _pickerNode;

    private DisplayNode? _hexNode;

    /// <summary>The colour the hint was last judged for, so a frame that changes nothing judges nothing.</summary>
    private Rgba? _hintColor;

    /// <summary>The hint naming the board the colour is hard to see on; null while it reads or the picker is not for ink.</summary>
    private string? _hintText;

    private DisplayNode? _hintNode;

    private DisplayNode? _fixNode;

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bounds = Bounds;
        if ( IsArrangementStale( bounds ) )
        {
            ArrangeNodes( bounds );
        }

        builder.Add( PickerNode( bounds ) );
        builder.Add( HexNode( bounds ) );
        AddHint( builder, bounds );
        builder.Add( Node( PropertyNames.PickerRevert, Regions.Revert,
            new WidgetVisual( WidgetKinds.Button, _app.UiText.Picker.Revert, Enabled: _color != _old )
            { Look = WidgetLook.Pill, Destructive = _color != _old } ) );
        AddPalette( builder );
        foreach ( var node in _staticNodes )
        {
            builder.Add( node );
        }
    }

    private bool IsArrangementStale( Rect2 bounds ) => _nodeBounds != bounds || _labelledPalette != _app.ChosenPalette || _shownRecents != _app.RecentColors ||
                                                       _nodeLanguage != _app.UiText.Language || _nodeUpward != Placement.Upward;

    private void ArrangeNodes( Rect2 bounds )
    {
        _nodeBounds = bounds;
        _nodeLanguage = _app.UiText.Language;
        _nodeUpward = Placement.Upward;
        _shownPalette = _app.Palette;
        _labelledPalette = _app.ChosenPalette;
        _shownRecents = _app.RecentColors;
        _labels = Labels( _app.UiText );
        _staticNodes.Clear( );
        _paletteNodes.Clear( );
        var regions = Regions;
        AddActions( regions );

        _staticNodes.Add( Node( PropertyNames.PickerDone, regions.Done,
            new WidgetVisual( WidgetKinds.Button, _app.UiText.Picker.Done ) { Look = WidgetLook.Pill, Positive = true } ) );

        ArrangePalette( regions );
        ArrangeRecents( regions );
        _pickerNode = null;
        _hexNode = null;
        _hintColor = null;
        _hintNode = null;
        _fixNode = null;
    }

    private PickerLabels Labels( UiText text ) => new( _edit.Caption?.Invoke( text.Picker ) ?? text.Paint.Color, text.Paint.Original, text.Paint.Preview,
        text.Picker.Lightness,
        text.Picker.Chroma, text.Picker.Hue, text.Picker.Alpha );

    private void AddActions( PickerRegions regions )
    {
        string[] names = [LocalNames.Copy, LocalNames.Paste, LocalNames.Sample];
        string[] labels = [_app.UiText.Picker.Copy, _app.UiText.Picker.Paste, _app.UiText.Picker.Pick];
        string[] icons = [ProtocolNames.PickerCopy, ProtocolNames.PickerPaste, ProtocolNames.PickerEyedropper];
        for ( var i = 0; i < names.Length; i++ )
        {
            _staticNodes.Add( Node( PropertyNames.Picker + names[i], regions.Action( i, ActionCount ),
                new WidgetVisual( WidgetKinds.Button, labels[i] ) { IconKey = icons[i], Look = WidgetLook.Action } ) );
        }

        if ( _edit.Default is not null )
        {
            _staticNodes.Add( Node( PropertyNames.PickerDefault, regions.Action( DefaultAction, DefaultActionCount ),
                new WidgetVisual( WidgetKinds.Button, _app.UiText.Picker.Default ) { IconKey = ProtocolNames.MenuReplay, Look = WidgetLook.Action } ) );
        }
    }

    private void ArrangePalette( PickerRegions regions )
    {
        for ( var i = 0; i < _shownPalette.Length; i++ )
        {
            _paletteNodes.Add( Node( PropertyNames.PickerPalette + i, regions.PaletteSwatch( i, _shownPalette.Length ),
                new WidgetVisual( WidgetKinds.Swatch, _app.PaletteLabel( i ) )
                { Color = _shownPalette[i], Checked = _shownPalette[i] == _color, Look = WidgetLook.Chip } ) );
        }
    }

    private void ArrangeRecents( PickerRegions regions )
    {
        for ( var i = 0; i < _shownRecents.Length && i < RecentShown; i++ )
        {
            var recent = _shownRecents[i];
            _staticNodes.Add( Node( PropertyNames.PickerRecent + i, regions.Swatch( i ),
                new WidgetVisual( WidgetKinds.Swatch, recent.ToHex( ) ) { Color = recent, Look = WidgetLook.Chip } ) );
        }

        if ( _shownRecents.IsEmpty )
        {
            _staticNodes.Add( Node( PropertyNames.PickerRecentEmpty, regions.Recent, new WidgetVisual( WidgetKinds.Hint,
                _app.UiText.Picker.NoRecentColors ) ) );
        }
    }

    private static DisplayNode Node( string key, Rect2 bounds, object visual ) => new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, visual );

    /// <summary>The picker's own visual, made again only when the colour, the hex text or the shade shown changes.</summary>
    private DisplayNode PickerNode( Rect2 bounds )
    {
        var shown = _shade.InGamut( );
        if ( _pickerNode?.Payload is ColorPickerVisual current && current.Current == _color && current.Hex == _hex && current.Shade == shown )
        {
            return _pickerNode;
        }

        _pickerNode = Node( PropertyNames.PropertyNamesPicker, bounds, new ColorPickerVisual( _old, _color, _hex )
        {
            Shade = shown,
            Upward = Placement.Upward,
            Labels = _labels,
            Readouts = Readouts( shown )
        } );

        return _pickerNode;
    }

    private PickerReadouts Readouts( Oklch shown )
    {
        var text = _app.UiText.Picker;

        return new( text.LightnessValue( shown.Lightness ), text.ChromaValue( shown.Chroma ), text.HueValue( shown.Hue ),
            text.AlphaValue( _color.A / ( double ) byte.MaxValue ) );
    }

    private DisplayNode HexNode( Rect2 bounds )
    {
        if ( _hexNode?.Payload is WidgetVisual hex && hex.Label == _hex && hex.Checked == _replaceHex )
        {
            return _hexNode;
        }

        _hexNode = Node( PropertyNames.PickerHex, Regions.Hex,
            new WidgetVisual( WidgetKinds.TextField, _hex, Focused: true ) { Checked = _replaceHex } );

        return _hexNode;
    }

    /// <summary>While ink is hard to see on the board: the hint naming the board, and Make readable.</summary>
    private void AddHint( DisplayListBuilder builder, Rect2 bounds )
    {
        if ( JudgedHint( ) is not { } text )
        {
            return;
        }

        var regions = Regions;
        if ( _hintNode?.Payload is not WidgetVisual hint || hint.Label != text )
        {
            _hintNode = Node( PropertyNames.PickerWarning, regions.HintText, new WidgetVisual( WidgetKinds.Hint, text ) { Warning = true } );
        }

        _fixNode ??= Node( PropertyNames.PickerFix, regions.Fix,
            new WidgetVisual( WidgetKinds.Button, _app.UiText.Picker.MakeReadable ) { Look = WidgetLook.Pill } );

        builder.Add( _hintNode );
        builder.Add( _fixNode );
    }

    /// <summary>The hint for ink of the current colour, naming the board it is hard to see on; judged again only when the colour changes.</summary>
    private string? JudgedHint( )
    {
        if ( !_edit.Ink )
        {
            return null;
        }

        if ( _hintColor != _color )
        {
            _hintColor = _color;
            _hintText = Hint( _app.HardToSeeOn( _color ) );
        }

        return _hintText;
    }

    private string? Hint( string? board ) => board is null ? null : _app.UiText.Picker.HardToSeeOn( board );

    private void AddPalette( DisplayListBuilder builder )
    {
        for ( var i = 0; i < _paletteNodes.Count; i++ )
        {
            var node = _paletteNodes[i];
            var visual = ( WidgetVisual ) node.Payload;
            var selected = _shownPalette[i] == _color;
            if ( visual.Checked != selected )
            {
                _paletteNodes[i] = node = node with { Payload = visual with { Checked = selected } };
            }

            builder.Add( node );
        }
    }
}

file static class LocalNames
{
    internal const string Copy = "copy";

    internal const string Paste = "paste";

    internal const string Sample = "sample";
}
