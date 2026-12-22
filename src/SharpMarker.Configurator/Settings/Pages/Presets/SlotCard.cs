using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// One preset slot's card. A saved slot shows its tool, a swatch of its colour, its width and its opacity, and edits the last three; Clear
/// asks first and leaves the slot empty in the draft. An empty slot says which key saves the current tool there, from the edited key
/// bindings. A card is built for one state of the library, and the page builds it again when a slot is cleared.
/// </summary>
internal sealed class SlotCard
{
    internal const string ColorSuffix = "color";

    internal const string WidthSuffix = "width";

    internal const string OpacitySuffix = "opacity";

    internal const string ClearSuffix = "clear";

    internal const string CaptionSuffix = "caption";

    private const double TileWidth = 32;

    private const double TileHeight = 24;

    private const double OpacityPage = 10;

    private const double WidthStep = 0.5;

    private const double WidthPage = 5;

    private static readonly SliderRange OpacityRange = new( 0, PresetNames.PercentScale, 1, OpacityPage );

    private readonly PresetsPage _page;

    private readonly string _prefix;

    private readonly Border _tile = new( )
    {
        Width = TileWidth,
        Height = TileHeight,
        CornerRadius = new CornerRadius( 4 ),
        BorderBrush = CompanionTheme.Brushes.BorderStrong,
        BorderThickness = new Thickness( 1 ),
        VerticalAlignment = VerticalAlignment.Center,
        ClipToBounds = true
    };

    private readonly TextBlock _caption = new( )
    {
        FontSize = CompanionTheme.Type.Description.Size,
        Foreground = CompanionTheme.Brushes.TextMuted,
        TextWrapping = TextWrapping.Wrap
    };

    private readonly TextBlock _problem = new( ) { Foreground = CompanionTheme.Brushes.Danger.Foreground, TextWrapping = TextWrapping.Wrap };

    private readonly Border _problemRow = new( )
    {
        Padding = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
        IsVisible = false
    };

    private SliderField? _width;

    private ConfirmAction? _clear;

    private bool _built;

    /// <param name="page">The page the card is on.</param>
    /// <param name="index">The slot's place, counting from zero.</param>
    /// <param name="slot">The slot as the library holds it, or none for an empty slot.</param>
    internal SlotCard( PresetsPage page, int index, PresetSlot? slot )
    {
        _page = page;
        Index = index;
        _prefix = PresetsNames.Scope( PresetsNames.SlotPrefix, index );
        _caption.Name = _prefix + CaptionSuffix;
        var rows = new StackPanel( );
        rows.Children.Add( new Border { Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ), Child = _page.SlotPreview( index ) } );
        rows.Children.Add( Header( slot ) );
        if ( slot is not null )
        {
            _clear!.Prompt.Margin = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit );
            rows.Children.Add( _clear.Prompt );
            rows.Children.Add( Field( _page.Text.Presets.Color, Color( slot ) ) );
            rows.Children.Add( Field( _page.Text.Presets.WidthLabel, Width( slot ) ) );
            rows.Children.Add( Field( _page.Text.Presets.OpacityLabel, Opacity( slot ) ) );
        }

        SettingsLayout.Separate( rows );
        AutomationProperties.SetLiveSetting( _problem, AutomationLiveSetting.Polite );
        _problemRow.Child = _problem;
        rows.Children.Add( _problemRow );
        View = SettingsLayout.Card( rows );
        View.Name = _prefix + PresetsNames.CardPart;
        View.Focusable = slot is null;
        ShowLook( slot );
        _built = true;
    }

    internal Border View { get; }

    internal int Index { get; }

    internal ConfirmAction? Clear => _clear;

    /// <summary>Shows the key that saves the current tool here, from the edited configuration, while the slot is empty.</summary>
    internal void ShowKeys( AppConfig config, PresetSlot? slot )
    {
        if ( slot is null )
        {
            _caption.Text = SlotHints.Empty( config, Index, _page.Text.Presets );
        }
    }

    /// <summary>Moves the width slider's ends to the configuration's thickness limits.</summary>
    internal void ShowLimits( float minimum, float maximum ) =>
        _width?.Configure( new SliderRange( minimum, maximum, WidthStep, WidthPage ) );

    /// <summary>Brings the card into view and highlights it, focusing its first control.</summary>
    internal void Reveal( )
    {
        PageScroll.BringIntoView( View );
        _page.FocusNamed( _prefix + (_clear is null ? PresetsNames.CardPart : ColorSuffix) );
        RowSpotlight.Show( View );
    }

    internal void ShowIssue( string? message )
    {
        _problem.Text = message;
        _problemRow.IsVisible = message is not null;
    }

    private Border Header( PresetSlot? slot )
    {
        var titles = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add( new TextBlock
        {
            Text = _page.Text.Presets.Slot( Index, slot ),
            FontSize = CompanionTheme.Type.Title.Size,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            TextTrimming = TextTrimming.CharacterEllipsis
        } );

        titles.Children.Add( _caption );
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*,Auto" ), ColumnSpacing = 1.5 * CompanionTheme.Unit };
        header.Children.Add( _tile );
        Grid.SetColumn( titles, 1 );
        header.Children.Add( titles );
        if ( slot is not null )
        {
            _clear = ClearAction( slot );
            Grid.SetColumn( _clear.Trigger, 2 );
            header.Children.Add( _clear.Trigger );
        }

        return new Border
        {
            Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            Child = header
        };
    }

    private ConfirmAction ClearAction( PresetSlot slot )
    {
        var clear = new ConfirmAction( _page.Text.Controls, _prefix + ClearSuffix, _page.Text.Presets.Clear, _page.Text.Presets.Clear,
            SettingsTheme.ControlHeight, ( ) => _page.ClearSlot( Index ) );
        clear.Question = _page.Text.Presets.ClearSlotQuestion( _page.Text.Presets.Slot( Index, slot ) );
        AutomationProperties.SetName( clear.Trigger, _page.Text.Presets.ClearSlotName( Index + 1 ) );

        return clear;
    }

    /// <summary>A row of the slot; its control says in its name which slot it belongs to, so the label is for the eye only.</summary>
    private static Border Field( string label, Control control ) => SettingsLayout.Row( SettingsLayout.Labels( label, "" ), control );

    private ColorField Color( PresetSlot slot )
    {
        var field = new ColorField( _page.Text.Controls, _prefix + ColorSuffix, _page.Text.Presets.SlotColor( Index + 1 ), false, OnColorEdited );
        field.Show( StyleColors.Hex( slot.Style.Stroke ) );

        return field;
    }

    private SliderField Width( PresetSlot slot )
    {
        var range = new SliderRange( _page.MinimumWidth, _page.MaximumWidth, WidthStep, WidthPage );
        _width = new SliderField( _prefix + WidthSuffix, _page.Text.Presets.SlotWidth( Index + 1 ), range, value => _page.Text.Presets.Width( ( float ) value ),
            OnWidthEdited );

        _width.Show( slot.Style.Width );

        return _width;
    }

    private SliderField Opacity( PresetSlot slot )
    {
        var field = new SliderField( _prefix + OpacitySuffix, _page.Text.Presets.SlotOpacity( Index + 1 ), OpacityRange,
            value => _page.Text.Presets.Percent( value / PresetNames.PercentScale ), OnOpacityEdited );

        field.Show( Math.Round( slot.Style.Opacity * PresetNames.PercentScale ) );

        return field;
    }

    private void OnColorEdited( string text )
    {
        if ( StyleColors.Parse( text ) is { } value )
        {
            Edit( library => StyleEdits.SetSlotColor( library, Index, value ) );
        }
    }

    private void OnWidthEdited( double width ) => Edit( library => StyleEdits.SetSlotWidth( library, Index, ( float ) width ) );

    private void OnOpacityEdited( double percent ) =>
        Edit( library => StyleEdits.SetSlotOpacity( library, Index, ( float ) (percent / PresetNames.PercentScale) ) );

    private void Edit( Func<StyleLibrary, StyleLibrary> change )
    {
        if ( !_built )
        {
            return;
        }

        _page.Edit( change );
        ShowLook( _page.Slot( Index ) );
    }

    /// <summary>The tile in the slot's colour, crossed out while empty, and a line with its width and opacity.</summary>
    private void ShowLook( PresetSlot? slot )
    {
        if ( slot is null )
        {
            _tile.Background = Brushes.Transparent;
            _tile.Child = new Path { Data = Geometry.Parse( "M 0 24 L 32 0" ), Stroke = CompanionTheme.Brushes.TextFaint, StrokeThickness = 1 };

            return;
        }

        _tile.Background = StyleColors.Brush( slot.Style.Stroke );
        _tile.Child = null;
        _caption.Text = _page.Text.Presets.SlotSummary( slot.Style.Width, slot.Style.Opacity );
    }
}
