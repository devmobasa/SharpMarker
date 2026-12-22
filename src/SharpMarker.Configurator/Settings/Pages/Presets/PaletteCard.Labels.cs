using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

internal sealed partial class PaletteCard
{
    internal const string LabelInfix = "label_";

    internal const string CaptionInfix = "caption_";

    private const double CaptionWidth = 76;

    private string ResolvedLabel( int color, string hex ) =>
        QuickColorLabels.Resolve( _page.Library.Palettes[Index], color, _page.Text.Controls.QuickColors ) ?? hex;

    /// <summary>What a screen reader calls a chip: its colour's label and the palette it is in.</summary>
    private string ChipName( string label ) => _page.Text.Controls.Named( label, _page.Library.Palettes[Index].Name );

    private TextBlock LabelCaption( int color, ColorField field, Rgba value )
    {
        var caption = new TextBlock
        {
            Name = PresetsNames.PaletteTool( Index, CaptionInfix, color ),
            Text = ResolvedLabel( color, StyleColors.Hex( value ) ),
            Width = CaptionWidth,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        field.Describe( ChipName( caption.Text ) );
        var palette = _page.Library.Palettes[Index];
        var box = new TextBox
        {
            Name = PresetsNames.PaletteTool( Index, LabelInfix, color ),
            Text = palette.Labels is { IsDefaultOrEmpty: false } labels && color < labels.Length ? labels[color] : "",
            MaxLength = StyleLibraryLimits.MaximumLabelLength,
            PlaceholderText = QuickColorLabels.Resolve( palette, color, _page.Text.Controls.QuickColors )
        };

        AutomationProperties.SetName( box, _page.Text.Presets.Label );
        var editor = new StackPanel { Spacing = CompanionTheme.Unit };
        editor.Children.Add( new TextBlock { Text = _page.Text.Presets.Label } );
        editor.Children.Add( box );
        (( StackPanel ) field.Popup.Content!).Children.Add( editor );
        var reported = box.Text;
        box.TextChanged += ( _, _ ) =>
        {
            if ( box.Text == reported )
            {
                return;
            }

            reported = box.Text;
            OnLabelEdited( color, box );
        };

        return caption;
    }

    private void OnLabelEdited( int color, TextBox box )
    {
        if ( !CanEditLabel( ) )
        {
            return;
        }

        _page.Edit( library => StyleEdits.SetPaletteLabel( library, Index, color, box.Text ?? "" ) );
        box.PlaceholderText = QuickColorLabels.Resolve( _page.Library.Palettes[Index], color, _page.Text.Controls.QuickColors );
    }

    private bool CanEditLabel( ) => _built && View.Parent is not null && HasCurrentChips( );
}
