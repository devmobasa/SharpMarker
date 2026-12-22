using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    private const double ThumbnailHeight = 96;

    private static double CaptionFontSize => CompanionTheme.Type.Caption.Size;

    private const double SelectionBorderWidth = 2;

    private readonly Func<StylePreviewRenderer> _renderer;

    private readonly List<GalleryEntry> _entries = [];

    private string? _selectedId;

    private GalleryEntry? _selected;

    internal string? SelectedId => _selected?.Id ?? _selectedId;

    private void ReconcileGallery( )
    {
        var previous = _entries.ToArray( );
        _entries.Clear( );
        foreach ( var shipped in StylePreviewRenderer.ShippedBoards )
        {
            AddEntry( previous, shipped with { Name = _text.Boards.Shipped[shipped.Id] }, _cards.Find( card => card.Id == shipped.Id ) );
        }

        foreach ( var card in _cards.Where( card => !StylePreviewRenderer.ShippedBoards.Any( shipped => shipped.Id == card.Id ) ) )
        {
            var shipped = card.Id == StylePreviewRenderer.DesktopBoard.Id ? StylePreviewRenderer.DesktopBoard : null;
            AddEntry( previous, shipped, card );
        }

        foreach ( var retired in previous.Except( _entries ) )
        {
            retired.Dispose( );
        }

        _templates.Children.Clear( );
        foreach ( var entry in _entries )
        {
            _templates.Children.Add( entry.View );
            entry.Refresh( );
        }

        var selected = _entries.Find( entry => ReferenceEquals( entry, _selected ) ) ?? _entries.Find( entry => entry.Id == _selectedId ) ?? _entries[0];
        Select( selected );
    }

    private void AddEntry( GalleryEntry[] previous, BoardTemplateConfig? shipped, TemplateCard? card )
    {
        var id = card?.Id ?? shipped!.Id;
        var existing = previous.FirstOrDefault( entry => ReferenceEquals( entry.Card, card ) && entry.Shipped?.Id == shipped?.Id && entry.NamedId == id );
        _entries.Add( existing ?? new GalleryEntry( this, shipped, card ) );
    }

    private void Select( GalleryEntry entry, bool focusName = false )
    {
        if ( !ReferenceEquals( _selected, entry ) )
        {
            Withdraw( );
            _selected = entry;
            ShowEditor( entry );
        }

        _selectedId = entry.Id;
        foreach ( var card in _entries )
        {
            card.Selection( ReferenceEquals( card, entry ) );
        }

        RefreshEditor( );
        if ( focusName )
        {
            _editorCard?.FocusName( );
        }
    }

    private void TemplateEdited( TemplateCard card )
    {
        Withdraw( );
        var entry = _entries.Find( entry => ReferenceEquals( entry.Card, card ) );
        entry?.Refresh( );
        if ( ReferenceEquals( entry, _selected ) )
        {
            _selectedId = card.Id;
            RefreshEditor( );
        }
    }

    internal void RefreshGallery( )
    {
        foreach ( var entry in _entries )
        {
            entry.Refresh( );
        }

        RefreshEditor( );
    }

    private object PreviewKey( BoardTemplateConfig template )
    {
        var drawing = _document.Config.Drawing;

        return (template, drawing.DefaultColor, drawing.DefaultThickness, drawing.FontFamily, drawing.FontSize,
            drawing.FontWeight, drawing.FontItalic, drawing.TextHalo, drawing.TextBackground, drawing.SmoothingPasses,
            drawing.StrokeHalo, drawing.TextHaloColor, drawing.FillShapes);
    }

    public void Dispose( )
    {
        foreach ( var entry in _entries )
        {
            entry.Dispose( );
        }

        _large?.Dispose( );
    }

    private sealed partial class GalleryEntry : IDisposable
    {
        private readonly BoardsPage _page;

        private readonly TextBlock _name = new( ) { FontWeight = CompanionTheme.Type.BodyStrong.Weight, TextTrimming = TextTrimming.CharacterEllipsis };

        private readonly TextBlock _id = new( )
        {
            FontFamily = CompanionTheme.Type.Monospace,
            FontSize = CaptionFontSize,
            Foreground = CompanionTheme.Brushes.TextMuted,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        private readonly TextBlock _tag = new( ) { FontSize = CaptionFontSize, Foreground = CompanionTheme.Brushes.TextMuted };

        private readonly Border _start;

        private readonly StylePreviewImage _image;

        private readonly Button _select;

        private readonly Button _menu;

        private bool _isSelected;

        private readonly Border _content;

        internal GalleryEntry( BoardsPage page, BoardTemplateConfig? shipped, TemplateCard? card )
        {
            _page = page;
            Shipped = shipped;
            Card = card;
            NamedId = Id;
            _image = new StylePreviewImage( BoardsNames.GalleryPart( Id, BoardsNames.Thumbnail ),
                ( width, height, scale ) => page._renderer( ).RenderBoard( Value, page._document.Config, width, height, scale ), ShowFailure )
            { Height = ThumbnailHeight };

            _start = SettingsLayout.Chip( page._text.Boards.StartBoard );
            _start.Name = BoardsNames.GalleryPart( Id, BoardsNames.StartChip );
            _start.HorizontalAlignment = HorizontalAlignment.Left;
            var names = new StackPanel { Spacing = CompanionTheme.Unit / 2, Children = { _name, _id, _tag, _start } };
            var body = new StackPanel
            {
                Spacing = CompanionTheme.Unit,
                Children = { new Border { CornerRadius = new( CompanionTheme.Metrics.ControlRadius ), ClipToBounds = true, Child = _image }, names }
            };

            _select = new Button
            {
                Name = BoardsNames.GalleryPart( Id, BoardsNames.Select ),
                Theme = CompanionTheme.Kit.SecondaryButton,
                Padding = new Thickness( CompanionTheme.Unit ),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                Content = body
            };

            _select.Click += ( _, _ ) => page.Select( this );
            _menu = MenuButton( );
            _content = new Border { Child = new Grid { Children = { _select, _menu } } };
            View = new Border
            {
                Name = BoardsNames.GalleryPart( Id, BoardsNames.Card ),
                BorderThickness = new Thickness( SelectionBorderWidth ),
                CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ),
                Child = _content
            };

            BuildConfirmation( );
            View.ContextRequested += ( _, args ) =>
            {
                ShowMenu( _menu );
                args.Handled = true;
            };
        }

        internal Border View { get; }

        internal BoardTemplateConfig? Shipped { get; }

        internal TemplateCard? Card { get; }

        internal BoardTemplateConfig Value => Card?.Value ?? Shipped!;

        internal string Id => Card?.Id ?? Shipped!.Id;

        internal string NamedId { get; }

        internal void Refresh( )
        {
            var value = Value;
            _name.Text = string.IsNullOrWhiteSpace( value.Name ) ? _page._text.Boards.UnnamedTemplate : value.Name;
            _id.Text = value.Id;
            _tag.Text = Tag( );
            _start.IsVisible = _page._document.Config.Boards.Start == Id;
            ShowNames( );
            AutomationProperties.SetHelpText( _select, _page._text.Boards.TemplateCaption( value.Id, _tag.Text ) );
            _image.Show( _page.PreviewKey( value ) );
        }

        internal void Selection( bool selected )
        {
            _isSelected = selected;
            View.BorderBrush = selected ? CompanionTheme.Brushes.Accent : Brushes.Transparent;
            ShowNames( );
        }

        /// <summary>Tells a screen reader which template the card and its menu belong to, and whether it is the one being edited.</summary>
        private void ShowNames( )
        {
            var name = _name.Text ?? "";
            AutomationProperties.SetName( _select, _isSelected ? _page._text.Controls.Chosen( name ) : name );
            AutomationProperties.SetName( _menu, _page._text.Controls.Named( _page._text.Boards.Actions, name ) );
        }

        internal void Focus( bool onProblem = false ) => (onProblem && Card?.Unsaved is not null ? Card.NameField : _select).Focus( );

        private string Tag( )
        {
            if ( Shipped is null )
            {
                return _page._text.Boards.Yours;
            }

            return Card is null ? _page._text.Boards.BuiltIn : _page._text.Boards.Customised;
        }

        private void ShowFailure( string? reason ) => AutomationProperties.SetHelpText( _image,
            reason is null ? null : _page._text.Previews.Failure( reason ) );

        public void Dispose( ) => _image.Dispose( );
    }

    private sealed partial class TemplateCard
    {
        internal BoardTemplateConfig Value => _draft;
    }
}
