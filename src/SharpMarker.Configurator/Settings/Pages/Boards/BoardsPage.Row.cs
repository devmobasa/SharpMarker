using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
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
