using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Previews;
using Tessera;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The Boards settings, template gallery and selected editor. A template is written only while it can be used, so a half-typed id
/// never drops it; the editor keeps the draft and says what is wrong.
/// </summary>
internal sealed partial class BoardsPage : ISettingsPage
{
    private readonly CultureInfo _formatCulture;

    private readonly ConfiguratorText _text;

    private readonly ConfigurationDocument _document;

    /// <summary>The rows the page does not build itself, which the window treats like the rows of a generated page.</summary>
    private readonly GeneratedSettingsPage _generated;

    private readonly Action _changed;

    /// <summary>Whether the page still shows what the document holds; a page a rebuild or a load has retired writes nothing.</summary>
    private readonly Func<bool> _current;

    private readonly BoardGalleryGrid _templates = new( ) { Name = BoardsNames.Gallery };

    private readonly List<TemplateCard> _cards = [];

    private readonly Button _add = new( );

    private int _made;

    /// <param name="document">The edited configuration.</param>
    /// <param name="generated">The generated rows of the page's settings.</param>
    /// <param name="changed">Runs after an edit.</param>
    /// <param name="current">Whether the page still belongs to the window's current build and the document's current content.</param>
    internal BoardsPage( ConfigurationDocument document, GeneratedSettingsPage generated, Action changed, ConfiguratorText text, CultureInfo formatCulture,
        Func<StylePreviewRenderer> renderer, string? selectedId = null, Func<bool>? current = null )
    {
        _current = current ?? (( ) => true);
        _text = text;
        _formatCulture = formatCulture;
        _document = document;
        _generated = generated;
        _changed = changed;
        _renderer = renderer;
        _selectedId = selectedId;
        Reset = PageReset( );
        View = SettingsLayout.Page( SettingsCatalog.Title( ConfiguratorSections.Boards, _text ),
            SettingsCatalog.SectionDescription( "boards", _text ), Reset.View );
        var rows = new StackPanel( );
        rows.Children.AddRange( generated.BareRows );

        SettingsLayout.Separate( rows );
        View.Children.Add( SettingsLayout.Card( rows ) );
        BuildRemovedNotice( );
        var gallery = new StackPanel { Spacing = CompanionTheme.Unit };
        gallery.Children.Add( new AdaptiveRow( SettingsLayout.CardTitle( _text.Boards.Templates ), AddButton( ) ) );
        gallery.Children.Add( SettingsLayout.Note( _text.Boards.TemplatesHelp ) );
        gallery.Children.Add( _templates );
        var galleryCard = SettingsLayout.Card( gallery );
        galleryCard.Padding = new Thickness( 2 * CompanionTheme.Unit );
        View.Children.Add( galleryCard );
        BuildEditor( );
        View.Children.Add( _editor );
        Fill( );
    }

    internal StackPanel View { get; }

    Control ISettingsPage.View => View;

    GeneratedSettingsPage ISettingsPage.Rows => _generated;

    /// <summary>Reveals a setting row or a template's card by key; the page takes every key it is asked for.</summary>
    bool ISettingsPage.Reveal( string key )
    {
        Reveal( key );

        return true;
    }

    string? ISettingsPage.Describe( string key, JsonNode? value ) =>
        key == BoardKeys.Start ? (( ISettingsPage ) _generated).Describe( key, value ) : null;

    void ISettingsPage.Refresh( SettingsSession session )
    {
        (( ISettingsPage ) _generated).Refresh( session );
        RefreshMarkers( );
    }

    void ISettingsPage.Leave( ) => DismissRemoval( );

    void ISettingsPage.Rescale( ) => RefreshGallery( );

    object? ISettingsPage.CaptureDrafts( ) => CaptureDrafts( );

    void ISettingsPage.RestoreDrafts( object drafts ) => RestoreDrafts( ( BoardDraftState ) drafts );

    /// <summary>
    /// One template's existing fields and validation, attached to the selected editor. Each edit is written while the template can be
    /// used; a start board on its id follows a new id. An invalid draft stays with its template across selections.
    /// </summary>
    private sealed partial class TemplateCard
    {
        private readonly BoardsPage _page;

        private readonly TextBlock _problem = new( ) { Foreground = CompanionTheme.Brushes.Warning.Foreground, TextWrapping = TextWrapping.Wrap };

        private readonly Border _problemRow = new( )
        {
            Padding = new Thickness( 2 * CompanionTheme.Unit, 0, 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ),
            IsVisible = false
        };

        private readonly TextBox _name;

        private readonly NumericUpDown _spacing;

        private readonly CheckBox _contrast;

        private BoardTemplateConfig _draft;

        private string _id;

        private Control? _flagged;

        private BoardCardProblem? _shownProblem;

        private bool _built;

        /// <param name="page">The page the card is on.</param>
        /// <param name="index">The template's place in the configuration.</param>
        /// <param name="template">The template, as the configuration holds it.</param>
        /// <param name="number">A number no other card of the page has, which names its controls.</param>
        internal TemplateCard( BoardsPage page, int index, BoardTemplateConfig template, int number )
        {
            _page = page;
            Index = index;
            Number = number;
            _draft = template;
            _id = template.Id;
            var prefix = BoardsNames.Scope( number );
            _name = Text( prefix + BoardsNames.Name, template.Name, null, ( draft, text ) => draft with { Name = text } );
            _spacing = Spacing( prefix + BoardsNames.Spacing, template.Spacing );
            _contrast = Switch( prefix + BoardsNames.Contrast, template.PenContrast, ( draft, on ) => draft with { PenContrast = on } );
            var rows = new StackPanel( );
            rows.Children.Add( Field( _page._text.Boards.Name, _page._text.Boards.NameHelp, _name ) );
            rows.Children.Add( Field( _page._text.Boards.Id, _page._text.Boards.IdHelp,
                Text( prefix + BoardsNames.Id, template.Id, null, ( draft, text ) => draft with { Id = text } ) ) );

            rows.Children.Add( Field( _page._text.Boards.Color, _page._text.Boards.ColorHelp,
                Color( prefix + BoardsNames.Color, _page._text.Boards.Color, template.Color, ( draft, text ) => draft with { Color = text } ) ) );

            rows.Children.Add( Field( _page._text.Boards.Paper, "", Paper( prefix + BoardsNames.Paper, template.Paper ) ) );
            rows.Children.Add( Field( _page._text.Boards.Spacing, _page._text.Boards.SpacingHelp, _spacing ) );
            rows.Children.Add( Field( _page._text.Boards.PenColor, _page._text.Boards.PenColorHelp,
                Color( prefix + BoardsNames.PenColor, _page._text.Boards.PenColor, template.PenColor, ( draft, text ) => draft with { PenColor = text } ) ) );

            rows.Children.Add( Field( _page._text.Boards.Contrast, _page._text.Boards.ContrastHelp, _contrast ) );

            rows.Children.Add( Field( _page._text.Boards.Pinned, _page._text.Boards.PinnedHelp,
                Switch( prefix + BoardsNames.Pinned, template.Pinned, ( draft, on ) => draft with { Pinned = on } ) ) );

            rows.Children.Add( Field( _page._text.Boards.Saved, _page._text.Boards.SavedHelp,
                Switch( prefix + BoardsNames.Persist, template.Persist, ( draft, on ) => draft with { Persist = on } ) ) );

            SettingsLayout.Separate( rows );
            AutomationProperties.SetLiveSetting( _problem, AutomationLiveSetting.Polite );
            _problemRow.Child = _problem;
            rows.Children.Add( _problemRow );
            View = SettingsLayout.Card( rows );
            View.Name = prefix + BoardsNames.Card;
            ShowLook( );
            _built = true;
        }

        internal Border View { get; }

        /// <summary>The template's place in the configuration, which moves up when one before it is removed.</summary>
        internal int Index { get; set; }

        /// <summary>Whether the configuration changed under the card, as on a reload, so its template is no longer in its place.</summary>
        internal bool Stale( ImmutableArray<BoardTemplateConfig> templates ) => Index < 0 || Index >= templates.Length || templates[Index].Id != _id;

        internal string Id => _id;

        internal int Number { get; }

        internal Control NameField => _name;

        internal void FocusName( )
        {
            PageScroll.BringIntoView( _name );
            _name.Focus( );
            _name.SelectAll( );
        }

        private static Border Field( string label, string description, Control control ) =>
            SettingsLayout.Row( SettingsLayout.Labels( label, description ), SettingsLayout.Labelled( control, label ) );

        private TextBox Text( string name, string? value, string? placeholder, Func<BoardTemplateConfig, string, BoardTemplateConfig> set )
        {
            var text = new TextBox
            {
                Name = name,
                Text = value ?? "",
                PlaceholderText = placeholder,
                Width = SettingsTheme.ControlWidth
            };

            text.TextChanged += ( _, _ ) => Edit( text, draft => set( draft, text.Text ?? "" ) );

            return text;
        }

        private ColorField Color( string name, string label, string? value, Func<BoardTemplateConfig, string, BoardTemplateConfig> set )
        {
            ColorField? color = null;
            color = new ColorField( _page._text.Controls, name, label, allowNone: true, text => Edit( color!, draft => set( draft, text ) ) );
            color.Show( value );

            return color;
        }

        private CheckBox Switch( string name, bool value, Func<BoardTemplateConfig, bool, BoardTemplateConfig> set )
        {
            var check = new CheckBox
            {
                Name = name,
                IsChecked = value,
                Theme = CompanionTheme.Kit.Switch,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            check.PropertyChanged += ( _, args ) =>
            {
                if ( args.Property == ToggleButton.IsCheckedProperty )
                {
                    Edit( check, draft => set( draft, check.IsChecked == true ) );
                }
            };

            return check;
        }

        private ComboBox Paper( string name, string value )
        {
            var combo = new ComboBox
            {
                Name = name,
                ItemsSource = BoardTemplateConfig
                    .Papers.Select( paper => BoardPaperChoice.Of( paper, _page._text.Boards ) )
                    .ToArray( ),
                SelectedItem = BoardPaperChoice.Of( value, _page._text.Boards ),
                Width = SettingsTheme.ControlWidth,
                ItemTemplate = new FuncDataTemplate<BoardPaperChoice>( ( paper, _ ) => new TextBlock { Text = paper?.ToString( ) } )
            };

            combo.SelectionChanged += ( _, _ ) =>
            {
                if ( combo.SelectedItem is BoardPaperChoice paper )
                {
                    Edit( combo, draft => draft with { Paper = paper.Id } );
                }
            };

            return combo;
        }

        private NumericUpDown Spacing( string name, int value )
        {
            var number = new NumericUpDown
            {
                NumberFormat = _page._formatCulture.NumberFormat,
                Name = name,
                Minimum = 8,
                Maximum = 200,
                Increment = 4,
                FormatString = "0",
                ParsingNumberStyle = NumberStyles.Integer,
                Value = value,
                Width = SettingsTheme.ControlWidth
            };

            number.PropertyChanged += ( _, args ) =>
            {
                if ( args.Property == NumericUpDown.ValueProperty && number.Value is { } edited )
                {
                    Edit( number, draft => draft with { Spacing = ( int ) edited } );
                }
            };

            return number;
        }

        /// <summary>
        /// Takes an edit from <paramref name="field"/> into the draft, and writes the draft while it can be used, else says why it cannot,
        /// on the card and as the field's help.
        /// </summary>
        private void Edit( Control field, Func<BoardTemplateConfig, BoardTemplateConfig> change )
        {
            // A field set while the card is built reports its first value, which the draft already holds.
            if ( !_built || Index < 0 )
            {
                return;
            }

            var next = change( _draft );
            if ( next == _draft )
            {
                return;
            }

            _draft = next;
            ShowLook( );
            _page.TemplateEdited( this );
            WriteOrExplain( field );
        }

        private void WriteOrExplain( Control field )
        {
            var shown = _shownProblem;
            _shownProblem = null;
            var issue = _draft.Problem( );
            var problem = issue is { } kind ? new BoardCardProblem( kind ) : null;
            if ( problem is null )
            {
                var (written, taken) = Write( _draft.Normalize( ) );
                if ( !written && taken is null )
                {
                    return;
                }

                problem = taken;
            }

            Show( field, problem );
            if ( problem != shown )
            {
                _page._changed( );
            }
        }

        /// <summary>
        /// Writes <paramref name="saved"/> in the template's place, a start board on its old id following a new one, unless the configuration
        /// changed under the card, which is then left alone, or another template has its id, which is the problem; both are checked as it
        /// is written, so a reload that lands first is never overwritten.
        /// </summary>
        private (bool Written, BoardCardProblem? Taken) Write( BoardTemplateConfig saved )
        {
            var before = _id;
            var written = false;
            BoardCardProblem? taken = null;
            _page.Update( boards =>
            {
                if ( Stale( boards.Templates ) )
                {
                    return boards;
                }

                if ( boards
                    .Templates.Where( ( template, index ) => index != Index && template.Id == saved.Id )
                    .Any( ) )
                {
                    taken = new BoardCardProblem( null, saved.Id );

                    return boards;
                }

                written = true;

                return boards with
                {
                    Templates = boards.Templates.SetItem( Index, saved ),
                    Start = boards.Start == before && !BoardsConfig.Shipped.Any( board => board.Id == before ) ? saved.Id : boards.Start
                };
            } );

            if ( written )
            {
                _id = saved.Id;
                if ( before != _id )
                {
                    _page._selectedId = _id;
                    _page.ReconcileGallery( );
                }

                _page.TemplateEdited( this );
            }

            return (written, taken);
        }

        /// <summary>Shows why the template cannot be used, or that it can, on the card and as the help of the field edited last.</summary>
        private void Show( Control field, BoardCardProblem? problem )
        {
            if ( _flagged is not null )
            {
                AutomationProperties.SetHelpText( _flagged, null );
            }

            _shownProblem = problem;
            _flagged = problem is null ? null : field;
            var text = problem?.In( _page._text.Boards );
            AutomationProperties.SetHelpText( field, text );
            _problem.Text = text;
            _problemRow.IsVisible = problem is not null;
        }

        /// <summary>
        /// Enables spacing for paper and contrast for a coloured board without its own pen colour; transparent boards keep the user's pen.
        /// </summary>
        private void ShowLook( )
        {
            var color = ColorText.Parse( _draft.Color );
            _spacing.IsEnabled = _draft.Paper != ConfigTokens.TokenNames.Plain;
            _contrast.IsEnabled = color is not null && ColorText.Parse( _draft.PenColor ) is null;
        }
    }
}
