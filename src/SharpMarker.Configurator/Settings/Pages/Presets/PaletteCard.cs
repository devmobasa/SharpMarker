using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// One quick-colour palette's card: its name, Delete palette with its question, and its colours as chips. A chip opens the colour flyout;
/// under it, the keys that choose one of the first eight in the overlay, and buttons that move the colour left or right and remove it;
/// + adds a colour. A chip hard to see on the default whiteboard or blackboard shows a warning dot. A card is built for one state of the
/// library; a change of structure makes the page build it again, so a card's number always names its palette.
/// </summary>
internal sealed partial class PaletteCard
{
    internal const string NameSuffix = "name";

    internal const string DeleteSuffix = "delete";

    internal const string AddSuffix = "add";

    internal const string ColorInfix = "color_";

    internal const string LeftInfix = "left_";

    internal const string RightInfix = "right_";

    internal const string RemoveInfix = "remove_";

    internal const string KeyInfix = "key_";

    internal const string LimitSuffix = "limit";

    private const double ToolSize = 24;

    private const double ChipGap = 8;

    private const double HiddenToolsOpacity = 0;

    private static double KeyFontSize => CompanionTheme.Type.Caption.Size;

    /// <summary>Every chip keeps a key line, empty past the keyed colours, so the buttons under the chips stay in one row.</summary>
    private const double KeyLineHeight = 14;

    private readonly PresetsPage _page;

    private readonly string _prefix;

    private readonly TextBox _name;

    private readonly ConfirmAction _delete;

    private readonly RowNames _names;

    private readonly TextBlock _problem = new( ) { Foreground = CompanionTheme.Brushes.Danger.Foreground, TextWrapping = TextWrapping.Wrap };

    private readonly Border _problemRow = new( )
    {
        Padding = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
        IsVisible = false
    };

    /// <summary>Each chip's readability, by its colour's place in the palette.</summary>
    private readonly Dictionary<int, PaletteChipWarning> _warnings = [];

    private readonly bool _built;

    /// <summary>The colour fields, captions and key lines, refreshed after edits without rebuilding their editors.</summary>
    private readonly List<(ColorField Field, TextBlock Key, TextBlock Caption)> _chips = [];

    /// <param name="page">The page the card is on.</param>
    /// <param name="index">The palette's place in the library.</param>
    /// <param name="palette">The palette as the library holds it.</param>
    /// <param name="canDelete">Whether another palette remains once this one is deleted.</param>
    internal PaletteCard( PresetsPage page, int index, ColorPalette palette, bool canDelete )
    {
        _page = page;
        Index = index;
        _prefix = PresetsNames.Scope( PresetsNames.PalettePrefix, index );
        Gallery = BuildGallery( );
        _names = new RowNames( page.Text.Controls, palette.Name );
        _name = NameBox( palette.Name );
        _delete = new ConfirmAction( _page.Text.Controls, _prefix + DeleteSuffix, _page.Text.Presets.DeletePalette, _page.Text.Presets.Delete,
            SettingsTheme.ControlHeight, ( ) => _page.DeletePalette( Index ) );
        _delete.Trigger.IsEnabled = canDelete;
        ToolTip.SetTip( _delete.Trigger, canDelete ? _page.Text.Presets.DeletePaletteHelp : _page.Text.Presets.KeepPalette );
        ShowName( palette.Name );
        var rows = new StackPanel( );
        rows.Children.Add( Header( ) );
        _delete.Prompt.Margin = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit );
        rows.Children.Add( _delete.Prompt );
        rows.Children.Add( Chips( palette ) );
        if ( palette.Colors.Length > QuickColorSlots.ShownLimit )
        {
            rows.Children.Add( Limit( ) );
        }

        AutomationProperties.SetLiveSetting( _problem, AutomationLiveSetting.Polite );
        _problemRow.Child = _problem;
        rows.Children.Add( _problemRow );
        View = SettingsLayout.Card( rows );
        View.Name = _prefix + PresetsNames.CardPart;
        _built = true;
        ShowGallery( palette );
    }

    internal Border View { get; }

    internal int Index { get; }

    internal ConfirmAction Delete => _delete;

    /// <summary>Brings the card into view, focuses its name and highlights it.</summary>
    internal void Reveal( )
    {
        PageScroll.BringIntoView( View );
        _name.Focus( );
        _name.SelectAll( );
        RowSpotlight.Show( View );
    }

    /// <summary>Names the keys of the first eight colours as the edited configuration binds them, under the chips and in their tooltips.</summary>
    internal void ShowKeys( AppConfig config )
    {
        if ( !HasCurrentChips( ) )
        {
            return;
        }

        ShowGallery( _page.Library.Palettes[Index] );
        for ( var slot = 0; slot < _chips.Count; slot++ )
        {
            var (field, line, caption) = _chips[slot];
            var hex = StyleColors.Hex( _page.Library.Palettes[Index].Colors[slot] );
            var keys = slot < QuickColorSlots.KeyedCount ? PaletteKeys.Keys( config, slot, _page.Text.Presets ) : "";
            line.Text = keys;
            var label = ResolvedLabel( slot, hex );
            caption.Text = label;
            field.Describe( ChipName( label ) );
            _warnings[slot].ShowKeys( label, keys );
        }
    }

    /// <summary>A structural edit refreshes the old cards once before it rebuilds them.</summary>
    private bool HasCurrentChips( ) => Index < _page.Library.Palettes.Length && _chips.Count == _page.Library.Palettes[Index].Colors.Length;

    /// <summary>Shows why the palette cannot be saved, or nothing when it can.</summary>
    internal void ShowIssue( string? message )
    {
        AutomationProperties.SetHelpText( _name, message );
        _problem.Text = message;
        _problemRow.IsVisible = message is not null;
    }

    private TextBox NameBox( string value )
    {
        var box = new TextBox
        {
            Name = _prefix + NameSuffix,
            Text = value,
            MaxLength = StyleLibraryLimits.MaximumNameLength,
            VerticalAlignment = VerticalAlignment.Center,
            PlaceholderText = _page.Text.Presets.PaletteName
        };

        AutomationProperties.SetName( box, _page.Text.Controls.Named( _page.Text.Presets.PaletteName, PresetNames.Number( Index ) ) );
        box.TextChanged += ( _, _ ) => OnNameEdited( box.Text ?? "" );

        return box;
    }

    private void OnNameEdited( string name )
    {
        if ( !_built )
        {
            return;
        }

        ShowName( name );
        _page.Edit( library => StyleEdits.RenamePalette( library, Index, name ) );
    }

    /// <summary>Makes the question and what a screen reader calls the card's buttons name the palette as it is called now.</summary>
    private void ShowName( string name )
    {
        _names.Rename( name );
        if ( string.IsNullOrWhiteSpace( name ) )
        {
            _delete.Question = _page.Text.Presets.DeleteUnnamedPalette;
            AutomationProperties.SetName( _delete.Trigger, _page.Text.Presets.DeletePaletteHelp );

            return;
        }

        _delete.Question = _page.Text.Presets.DeleteQuestion( name );
        AutomationProperties.SetName( _delete.Trigger, _page.Text.Presets.DeletePaletteName( name ) );
    }

    private Border Header( )
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = 1.5 * CompanionTheme.Unit };
        header.Children.Add( _name );
        Grid.SetColumn( _delete.Trigger, 1 );
        header.Children.Add( _delete.Trigger );

        return new Border { Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ), Child = header };
    }

    private Border Chips( ColorPalette palette )
    {
        var chips = new WrapPanel { ItemSpacing = ChipGap, LineSpacing = ChipGap };
        for ( var color = 0; color < palette.Colors.Length; color++ )
        {
            chips.Children.Add( Chip( color, palette.Colors[color], palette.Colors.Length ) );
        }

        chips.Children.Add( Add( palette.Colors.Length ) );

        return new Border
        {
            Padding = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            BorderThickness = new Thickness( 0, 1, 0, 0 ),
            Child = chips
        };
    }

    private StackPanel Chip( int color, Rgba value, int count )
    {
        var number = PresetNames.Number( color );
        var field = ColorChip( color, value, number );
        var warning = new PaletteChipWarning( _page.Text.Presets, field );
        warning.Show( value );
        _warnings[color] = warning;
        var left = Tool( LeftInfix, color, IconButtons.Left, _page.Text.Presets.MoveColorLeft( number ), color > 0 );
        var remove = Tool( RemoveInfix, color, IconButtons.Cross, _page.Text.Presets.RemoveColor( number ), true );
        var right = Tool( RightInfix, color, IconButtons.Right, _page.Text.Presets.MoveColorRight( number ), color < count - 1 );
        left.Click += ( _, _ ) => Move( color, -1 );
        right.Click += ( _, _ ) => Move( color, 1 );
        remove.Click += ( _, _ ) => Remove( color );
        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        tools.Children.Add( left );
        tools.Children.Add( remove );
        tools.Children.Add( right );

        var caption = LabelCaption( color, field, value );
        var chip = new StackPanel
        {
            Spacing = 2,
            Background = Brushes.Transparent,
            Children = { warning.View, caption, KeyLine( color, field, caption ), tools }
        };
        ShowToolsOnHover( chip, tools );

        return chip;
    }

    /// <summary>The line under a chip that names the keys choosing it in the overlay; empty past the first eight colours.</summary>
    private TextBlock KeyLine( int color, ColorField field, TextBlock caption )
    {
        var line = new TextBlock
        {
            Name = PresetsNames.PaletteTool( Index, KeyInfix, color ),
            FontSize = KeyFontSize,
            Height = KeyLineHeight,
            Foreground = CompanionTheme.Brushes.TextMuted,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        _chips.Add( (field, line, caption) );

        return line;
    }

    /// <summary>
    /// Shows a chip's move and remove buttons only while the pointer is over the chip or keyboard focus is inside it. They keep their
    /// place when hidden, so the grid does not jump, and stay reachable by Tab.
    /// </summary>
    private static void ShowToolsOnHover( StackPanel chip, StackPanel tools )
    {
        tools.Opacity = HiddenToolsOpacity;
        chip.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == InputElement.IsPointerOverProperty || args.Property == InputElement.IsKeyboardFocusWithinProperty )
            {
                tools.Opacity = chip.IsPointerOver || chip.IsKeyboardFocusWithin ? 1 : HiddenToolsOpacity;
            }
        };
    }

    private ColorField ColorChip( int color, Rgba value, string number )
    {
        ColorField? field = null;
        field = new ColorField( _page.Text.Controls, PresetsNames.PaletteColor( Index, color ), _page.Text.Presets.ColorName( number ), false,
            text => OnColorEdited( color, text ), compact: true );

        field.Show( StyleColors.Hex( value ) );

        return field;
    }

    private Button Tool( string infix, int color, Geometry glyph, string label, bool enabled )
    {
        var button = _names.Add( IconButtons.Create( PresetsNames.PaletteTool( Index, infix, color ), glyph, label, ToolSize ), label );
        button.IsEnabled = enabled;

        return button;
    }

    private TextBlock Limit( ) => new( )
    {
        Name = _prefix + LimitSuffix,
        Text = _page.Text.Presets.OnlyFirstShown( QuickColorSlots.ShownLimit ),
        Foreground = CompanionTheme.Brushes.Warning.Foreground,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit )
    };

    private Button Add( int count )
    {
        var add = IconButtons.Create( _prefix + AddSuffix, IconButtons.Plus, _page.Text.Presets.AddColor, SettingsTheme.ControlHeight );
        add.Theme = CompanionTheme.Kit.SecondaryButton;
        add.VerticalAlignment = VerticalAlignment.Top;
        _names.Add( add, _page.Text.Presets.AddColor );
        add.IsEnabled = count < StyleLibraryLimits.MaximumColors;
        add.Click += ( _, _ ) => AddColor( count );

        return add;
    }

    /// <summary>
    /// A colour edited in its flyout, whose chip says at once whether it is hard to see; text that is not yet a whole colour leaves the
    /// palette as it was.
    /// </summary>
    private void OnColorEdited( int color, string text )
    {
        if ( StyleColors.Parse( text ) is not { } value )
        {
            return;
        }

        _page.Edit( library => StyleEdits.SetPaletteColor( library, Index, color, value ) );
        if ( _warnings.TryGetValue( color, out var warning ) )
        {
            warning.Show( value );
        }
    }

    private void AddColor( int count )
    {
        _page.Edit( library => StyleEdits.AddPaletteColor( library, Index ) );
        _page.RebuildPalettes( PresetsNames.PaletteColor( Index, count ) );
    }

    private void Remove( int color )
    {
        _page.Edit( library => StyleEdits.RemovePaletteColor( library, Index, color ) );
        _page.RebuildPalettes( _prefix + AddSuffix );
    }

    private void Move( int color, int step )
    {
        _page.Edit( library => StyleEdits.MovePaletteColor( library, Index, color, step ) );
        _page.RebuildPalettes( PresetsNames.PaletteColor( Index, color + step ) );
    }
}
