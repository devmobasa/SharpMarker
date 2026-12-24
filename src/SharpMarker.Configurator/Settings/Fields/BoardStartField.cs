using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The start board choice: the default mode's board, the shipped boards, the other templates, and any unknown id.</summary>
internal static class BoardStartField
{
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<BoardsConfig> draft )
    {
        var shown = Array.Empty<BoardStartChoice>( );
        var combo = new ComboBox
        {
            Width = SettingsTheme.ControlWidth,
            ItemTemplate = new FuncDataTemplate<BoardStartChoice>( ( choice, _ ) => new TextBlock { Text = choice?.Label } )
        };

        void Show( JsonNode? value )
        {
            var selected = value?.GetValue<string>( );
            var choices = Choices( draft( ), selected, text );
            if ( !shown.SequenceEqual( choices ) )
            {
                shown = choices;
                combo.ItemsSource = choices;
            }

            var target = choices.Single( choice => choice.Id == selected );
            if ( !Equals( combo.SelectedItem, target ) )
            {
                combo.SelectedItem = target;
            }
        }

        Show( context.Value );
        combo.SelectionChanged += ( _, _ ) =>
        {
            if ( combo.SelectedItem is BoardStartChoice choice )
            {
                context.Change( choice.Id is null ? null : JsonValue.Create( choice.Id ) );
            }
        };

        return new FieldParts( combo, combo, Show, value => Describe( value, draft( ), text ) );
    }

    private static BoardStartChoice[] Choices( BoardsConfig boards, string? selected, ConfiguratorText text )
    {
        List<BoardStartChoice> choices =
        [
            new( null, text.Boards.DefaultModeBoard ),
            .. BoardsConfig.Shipped.Select( board => new BoardStartChoice( board.Id,
                boards.Templates.FirstOrDefault( template => template.Id == board.Id )?.Name ?? text.Boards.Shipped[board.Id] ) ),
            .. boards
                .Templates.Where( template => !BoardsConfig.Shipped.Any( board => board.Id == template.Id ) )
                .Select( template => new BoardStartChoice( template.Id, template.Name ) )
        ];

        if ( selected is not null && !choices.Any( choice => choice.Id == selected ) )
        {
            choices.Add( new( selected, text.Boards.UnknownBoard( selected ) ) );
        }

        return [.. choices];
    }

    private static string Describe( JsonNode? value, BoardsConfig boards, ConfiguratorText text )
    {
        var id = value?.GetValue<string>( );
        if ( id is null )
        {
            return text.Boards.DefaultModeBoard;
        }

        return boards.Templates.FirstOrDefault( board => board.Id == id )?.Name ?? text.Boards.Shipped.GetValueOrDefault( id, id );
    }
}
