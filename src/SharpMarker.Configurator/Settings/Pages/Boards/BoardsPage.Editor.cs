using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    private const double EditorPreviewHeight = 200;

    private const double EditorFieldsWidth = 440;

    private const double EditorPreviewMinimumWidth = 220;

    private readonly Border _editor = new( ) { Name = BoardsNames.Editor };

    private readonly Border _fields = new( ) { MaxWidth = EditorFieldsWidth };

    private readonly TextBlock _editorTitle = new( );

    private readonly TextBlock _previewHelp = new( ) { TextWrapping = Avalonia.Media.TextWrapping.Wrap, Foreground = CompanionTheme.Brushes.TextMuted };

    private readonly Button _customise = new( ) { Theme = CompanionTheme.Kit.SecondaryButton, Height = SettingsTheme.ControlHeight };

    private StylePreviewImage? _large;

    private TemplateCard? _editorCard;

    private void BuildEditor( )
    {
        _large = new StylePreviewImage( BoardsNames.LargePreview, ( width, height, scale ) =>
            _renderer( ).RenderBoard( _selected!.Value, _document.Config, width, height, scale ), reason =>
                _previewHelp.Text = reason is null ? _text.Boards.PreviewHelp : _text.Previews.Failure( reason ) )
        { Height = EditorPreviewHeight };

        _customise.Name = BoardsNames.Customise;
        _customise.Click += ( _, _ ) => CustomiseSelected( );
        var sample = new StackPanel
        {
            Spacing = CompanionTheme.Unit,
            VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                _editorTitle,
                new Border { CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ), ClipToBounds = true, Child = _large },
                _previewHelp,
                _customise
            }
        };

        _editor.Child = new AdaptiveRow( sample, _fields ) { EndWidth = EditorFieldsWidth, MinStartWidth = EditorPreviewMinimumWidth, IsTopAligned = true };
        _editor.Background = CompanionTheme.Brushes.Surface;
        _editor.CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius );
        _editor.Padding = new Thickness( 2 * CompanionTheme.Unit );
        _previewHelp.Text = _text.Boards.PreviewHelp;
    }

    private void ShowEditor( GalleryEntry entry )
    {
        var card = entry.Card;
        if ( card is null )
        {
            card = new TemplateCard( this, -1, entry.Value, -1 );
            card.MakeReadOnly( );
        }

        _editorCard = card;
        _fields.Child = card.View;
        _customise.IsVisible = entry.Shipped is not null;
        _customise.Content = entry.Card is null ? _text.Boards.Customise : _text.Boards.ResetBuiltIn;
    }

    private void RefreshEditor( )
    {
        if ( _selected is not { } entry )
        {
            return;
        }

        _editorTitle.Text = entry.Value.Name;
        _large?.Show( PreviewKey( entry.Value ) );
    }

    private void CustomiseSelected( )
    {
        if ( _selected is not { Shipped: { } shipped } entry )
        {
            return;
        }

        if ( entry.Card is { } card )
        {
            Remove( card );

            return;
        }

        var template = shipped with { Name = _text.Boards.Shipped[shipped.Id] };
        var index = _document.Config.Boards.Templates.Length;
        Update( boards => boards with { Templates = boards.Templates.Add( template ) } );
        var added = Card( index, template );
        SelectCard( added, spotlight: false );
    }

    private void SelectCard( TemplateCard card, bool spotlight )
    {
        var entry = _entries.Single( entry => ReferenceEquals( entry.Card, card ) );
        Select( entry );
        PageScroll.BringIntoView( entry.View );
        _editorCard?.FocusName( );
        if ( spotlight )
        {
            RowSpotlight.Show( entry.View );
        }
    }

    private sealed partial class TemplateCard
    {
        internal void MakeReadOnly( )
        {
            foreach ( var field in View.GetLogicalDescendants( ).OfType<Control>( ) )
            {
                if ( field is TextBox text )
                {
                    text.IsReadOnly = true;
                }
                else if ( field is ComboBox or NumericUpDown or CheckBox or ColorField )
                {
                    field.IsEnabled = false;
                }
            }
        }
    }
}
