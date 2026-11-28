using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>
/// The Balanced palette… form under the palette buttons: how many colours and which boards they are for, with the palette previewed as
/// chips. Add palette puts it into the draft as a new palette, which Discard takes back; Cancel closes the form.
/// </summary>
internal sealed class BalancedPaletteForm
{
    internal const string CountSuffix = ColorControlNames.CountSuffix;

    internal const string ToneSuffix = ColorControlNames.ToneSuffix;

    internal const string PreviewSuffix = ColorControlNames.PreviewSuffix;

    internal const string AddSuffix = ColorControlNames.AddSuffix;

    internal const string CancelSuffix = ColorControlNames.CancelSuffix;

    private const double ChipSize = 24;

    private const double ChipGap = 6;

    private static readonly BoardTone[] Tones = [BoardTone.Light, BoardTone.Dark, BoardTone.Both];

    private readonly PresetsText _text;

    private readonly NumericUpDown _count;

    private readonly ComboBox _tone = new( ) { Width = SettingsTheme.ControlWidth };

    private readonly WrapPanel _preview = new( ) { ItemSpacing = ChipGap, LineSpacing = ChipGap };

    private readonly Action<ImmutableArray<Rgba>, BoardTone> _add;

    /// <param name="text">The page's text.</param>
    /// <param name="name">The trigger's name, which the form's controls are named after.</param>
    /// <param name="add">Adds the palette made, for the boards it was made for.</param>
    internal BalancedPaletteForm( ConfiguratorText text, string name, Action<ImmutableArray<Rgba>, BoardTone> add )
    {
        _text = text.Presets;
        _add = add;
        _count = Count( name + CountSuffix );
        _tone.Name = name + ToneSuffix;
        _preview.Name = name + PreviewSuffix;
        AutomationProperties.SetName( _tone, _text.ReadsOn );
        foreach ( var tone in Tones )
        {
            _tone.Items.Add( new ComboBoxItem { Content = _text.BoardTone( tone ), Tag = tone } );
        }

        _tone.SelectedIndex = 0;
        _tone.SelectionChanged += ( _, _ ) => Preview( );
        Trigger = Button( name, _text.BalancedPalette, CompanionTheme.Kit.SecondaryButton );
        Trigger.Click += ( _, _ ) => Open( );
        var confirm = Button( name + AddSuffix, _text.AddBalancedPalette, CompanionTheme.Kit.PrimaryButton );
        confirm.Click += ( _, _ ) => Add( );
        var cancel = Button( name + CancelSuffix, text.Controls.Cancel, CompanionTheme.Kit.SecondaryButton );
        cancel.Click += ( _, _ ) => Close( );
        View = SettingsLayout.Card( Rows( confirm, cancel ) );
        View.IsVisible = false;
    }

    internal Button Trigger { get; }

    internal Border View { get; }

    internal NumericUpDown CountBox => _count;

    internal ComboBox ToneBox => _tone;

    /// <summary>The colours the form would add now.</summary>
    internal ImmutableArray<Rgba> Colors => BalancedPalette.Create( ChosenCount( ), ChosenTone( ) );

    internal void Open( )
    {
        View.IsVisible = true;
        Preview( );
        _count.Focus( );
    }

    internal void Close( )
    {
        View.IsVisible = false;
        Trigger.Focus( );
    }

    private StackPanel Rows( Button confirm, Button cancel )
    {
        var rows = new StackPanel { Spacing = CompanionTheme.Unit, Margin = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ) };
        rows.Children.Add( new TextBlock { Text = _text.BalancedPaletteTitle, FontWeight = CompanionTheme.Type.BodyStrong.Weight } );
        rows.Children.Add( SettingsLayout.Note( _text.BalancedPaletteHelp ) );
        rows.Children.Add( Choice( _text.ColorCount, _count ) );
        rows.Children.Add( Choice( _text.ReadsOn, _tone ) );
        rows.Children.Add( _preview );
        rows.Children.Add( new WrapPanel { ItemSpacing = CompanionTheme.Unit, Children = { confirm, cancel } } );

        return rows;
    }

    private static Grid Choice( string label, Control control )
    {
        var caption = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = CompanionTheme.Unit };
        row.Children.Add( caption );
        Grid.SetColumn( control, 1 );
        row.Children.Add( control );

        return row;
    }

    private NumericUpDown Count( string name )
    {
        var count = new NumericUpDown
        {
            Name = name,
            Minimum = BalancedPalette.MinimumCount,
            Maximum = BalancedPalette.MaximumCount,
            Increment = 1,
            FormatString = "0",
            ParsingNumberStyle = NumberStyles.Integer,
            NumberFormat = CultureInfo.InvariantCulture.NumberFormat,
            Value = BalancedPalette.DefaultCount,
            Width = SettingsTheme.ControlWidth
        };

        AutomationProperties.SetName( count, _text.ColorCount );
        count.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == NumericUpDown.ValueProperty )
            {
                Preview( );
            }
        };

        return count;
    }

    private static Button Button( string name, string label, Avalonia.Styling.ControlTheme theme ) => new( )
    {
        Name = name,
        Content = label,
        Theme = theme,
        Height = SettingsTheme.ControlHeight
    };

    private int ChosenCount( ) => ( int ) (_count.Value ?? BalancedPalette.DefaultCount);

    private BoardTone ChosenTone( ) => _tone.SelectedItem is ComboBoxItem { Tag: BoardTone tone } ? tone : BoardTone.Light;

    /// <summary>Shows the colours the form would add, as chips named by their hex.</summary>
    private void Preview( )
    {
        _preview.Children.Clear( );
        foreach ( var color in Colors )
        {
            var chip = new Border
            {
                Width = ChipSize,
                Height = ChipSize,
                CornerRadius = new CornerRadius( ChipSize / 4 ),
                Background = StyleColors.Brush( color ),
                BorderBrush = CompanionTheme.Brushes.BorderStrong,
                BorderThickness = new Thickness( 1 )
            };

            ToolTip.SetTip( chip, StyleColors.Hex( color ) );
            AutomationProperties.SetName( chip, StyleColors.Hex( color ) );
            _preview.Children.Add( chip );
        }
    }

    private void Add( )
    {
        _add( Colors, ChosenTone( ) );
        View.IsVisible = false;
    }
}
