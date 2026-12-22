using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    /// <summary>What one click of the peek delay's box adds or takes.</summary>
    private const int PeekDelayStepMs = 10;

    private Border Row( string key, Control control, string defaultText, Action reset )
    {
        var built = SettingRowBuilder.Build( ConfiguratorSections.Boards, key, control, control, defaultText, reset, _text,
            labels => AddPrerequisiteNote( labels, key ) );

        _markers[key] = built.Marker;

        return built.Row;
    }

    /// <summary>The note below a row that needs a switch, naming it; the Boards page's rows that need one follow it on the same card.</summary>
    private void AddPrerequisiteNote( StackPanel labels, string key )
    {
        if ( SettingsCatalog.Structure( ConfiguratorSections.Boards, key ).Requires is { } parent )
        {
            labels.Children.Add( SettingsLayout.Note( _text.Structure.UsedWhen( SettingRowBuilder.Label( ConfiguratorSections.Boards, parent, _text ) ) ) );
        }
    }

    private ComboBox Start( )
    {
        _start.Width = SettingsTheme.ControlWidth;
        _start.ItemTemplate = new FuncDataTemplate<BoardStartChoice>( ( choice, _ ) => new TextBlock { Text = choice?.Label } );
        _start.SelectionChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning && _start.SelectedItem is BoardStartChoice choice )
            {
                Update( boards => boards with { Start = choice.Id } );
            }
        };

        return _start;
    }

    /// <summary>The default mode's board, the shipped boards and the other templates, by the names their templates give; an unknown id is kept.</summary>
    private void ShowStart( ) => _quiet.Run( ListStartChoices );

    private void ListStartChoices( )
    {
        var boards = _document.Config.Boards;
        List<BoardStartChoice> choices =
        [
            new( null, _text.Boards.DefaultModeBoard ), .. BoardsConfig.Shipped.Select( board => new BoardStartChoice( board.Id,
                boards.Templates.FirstOrDefault( template => template.Id == board.Id )
                    ?.Name ??
                _text.Boards.Shipped[board.Id] ) ),
            .. boards
                .Templates.Where( template => !BoardsConfig.Shipped.Any( board => board.Id == template.Id ) )
                .Select( template => new BoardStartChoice( template.Id, template.Name ) )
        ];

        if ( boards.Start is { } start && !choices.Any( choice => choice.Id == start ) )
        {
            choices.Add( new( start, _text.Boards.UnknownBoard( start ) ) );
        }

        _start.ItemsSource = choices;
        _start.SelectedItem = choices.Single( choice => choice.Id == boards.Start );
    }

    /// <summary>The row of a setting that is a whole number, bound to it in the board settings' one list.</summary>
    private Border NumberRow( string key, (int Smallest, int Largest, int Step) range )
    {
        var setting = BoardSettings.Of( key );
        var unit = SettingsCatalog.Setting( ConfiguratorSections.Boards, key, _text ).Unit;
        var number = BoardNumberBox.Create( Number( setting, _document.Config.Boards ), range, unit, _formatCulture,
            edited => Update( boards => setting.Write( boards, edited ) ) );

        _numbers[key] = number;
        var shown = _text.Controls.NumberWithUnit( Number( setting, Defaults ).ToString( CultureInfo.InvariantCulture ), unit );

        return Row( key, number, shown, ( ) => ResetNumber( number, setting ) );
    }

    private Button AddButton( )
    {
        _add.Name = BoardsNames.AddTemplate;
        _add.Content = _text.Boards.AddTemplate;
        _add.Theme = CompanionTheme.Kit.SecondaryButton;
        _add.Height = SettingsTheme.ControlHeight;
        _add.HorizontalAlignment = HorizontalAlignment.Left;
        _add.Click += ( _, _ ) =>
        {
            // The id is chosen as the template is added, so a reload that lands first cannot take it.
            var template = new BoardTemplateConfig( );
            var index = 0;
            Update( boards =>
            {
                template = Added( boards.Templates );
                index = boards.Templates.Length;

                return boards with { Templates = boards.Templates.Add( template ) };
            } );

            var card = Card( index, template );
            ShowStart( );
            SelectCard( card, spotlight: true );
        };

        return _add;
    }

    /// <summary>A new template that can be used: Board N under the first id board-N that no template or shipped board has.</summary>
    private BoardTemplateConfig Added( ImmutableArray<BoardTemplateConfig> templates )
    {
        var taken = templates
            .Select( template => template.Id )
            .Concat( BoardsConfig.Shipped.Select( board => board.Id ) )
            .ToHashSet( );

        var number = Enumerable
            .Range( 1, int.MaxValue - 1 )
            .First( number => !taken.Contains( BoardNames.CustomPrefix + number.ToString( CultureInfo.InvariantCulture ) ) );

        return new( )
        {
            Id = BoardNames.CustomPrefix + number.ToString( CultureInfo.InvariantCulture ),
            Name = SavedNames.Board( number ),
            Color = "#f8f9fc",
            Paper = BoardPaperNames.Grid
        };
    }

    /// <summary>A card for each template, and the start board's choices to match.</summary>
    private void Fill( )
    {
        var templates = _document.Config.Boards.Templates;
        for ( var index = 0; index < templates.Length; index++ )
        {
            _cards.Add( Make( index, templates[index] ) );
        }

        ShowStart( );
        ReconcileGallery( );
    }

    /// <summary>A card for the template at <paramref name="index"/>, its controls named by a number no other card of the page has.</summary>
    private TemplateCard Card( int index, BoardTemplateConfig template )
    {
        var card = Make( index, template );
        _cards.Add( card );
        ReconcileGallery( );

        return card;
    }

    private TemplateCard Make( int index, BoardTemplateConfig template ) => new( this, index, template, _made++ );

    /// <summary>
    /// Removes the template of <paramref name="card"/>, unless the configuration changed under it. The other cards keep what is typed in
    /// them; selection stays if its card survives, otherwise it falls back to the first gallery entry.
    /// </summary>
    private void Remove( TemplateCard card )
    {
        // Checked as the configuration is changed, so a reload that lands first leaves it alone.
        var removed = false;
        var template = new BoardTemplateConfig( );
        Update( boards =>
        {
            removed = !card.Stale( boards.Templates );
            if ( removed )
            {
                template = boards.Templates[card.Index];
            }

            return removed ? boards with { Templates = boards.Templates.RemoveAt( card.Index ) } : boards;
        } );

        if ( !removed )
        {
            return;
        }

        DismissRemoval( );
        var place = _cards.IndexOf( card );
        var entry = _entries.Single( entry => ReferenceEquals( entry.Card, card ) );
        var position = _templates.Children.IndexOf( entry.View );
        _cards.RemoveAt( place );
        foreach ( var later in _cards.Skip( place ) )
        {
            later.Index--;
        }

        ReconcileGallery( );
        OfferUndo( template, place, position );
        ShowStart( );
        _selected?.Focus( );
    }

    private void Update( Func<BoardsConfig, BoardsConfig> change )
    {
        // A card's text boxes report their text a moment after it is set, so a card a rebuild or a load has retired can still report.
        if ( !_current( ) )
        {
            return;
        }

        _document.Update( config => config with { Boards = change( config.Boards ) } );
        RetryTakenIds( );
        _changed( );
    }
}
