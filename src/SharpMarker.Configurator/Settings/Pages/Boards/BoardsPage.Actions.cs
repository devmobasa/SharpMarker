using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    private string? _confirmationStamp;

    internal void Withdraw( )
    {
        foreach ( var entry in _entries )
        {
            entry.Withdraw( );
        }

        _confirmationStamp = null;
    }

    private void WithdrawWhenEdited( )
    {
        if ( _confirmationStamp is { } stamp && stamp != SettingsDefaults.Stamp( _document.Config ) )
        {
            Withdraw( );
        }
    }

    private void Duplicate( GalleryEntry source )
    {
        var value = source.Value;
        if ( source.Card is { } cardToCopy )
        {
            if ( cardToCopy.Stale( _document.Config.Boards.Templates ) )
            {
                return;
            }

            value = _document.Config.Boards.Templates[cardToCopy.Index];
        }

        var template = Copy( value );
        var index = source.Card is { } original ? original.Index + 1 : 0;
        Update( boards => boards with { Templates = boards.Templates.Insert( index, template ) } );
        foreach ( var later in _cards.Where( card => card.Index >= index ) )
        {
            later.Index++;
        }

        var card = Make( index, template );
        _cards.Insert( index, card );
        ReconcileGallery( );
        ShowStart( );
        SelectCard( card, spotlight: true );
    }

    private BoardTemplateConfig Copy( BoardTemplateConfig source )
    {
        var templates = _document.Config.Boards.Templates;
        var number = 1;
        var id = CopyId( source.Id, number );
        while ( templates.Any( template => template.Id == id ) || BoardsConfig.Shipped.Any( board => board.Id == id ) )
        {
            id = CopyId( source.Id, ++number );
        }

        var nameNumber = 1;
        var name = CopyName( source.Name, nameNumber );
        while ( templates.Any( template => template.Name == name ) )
        {
            name = CopyName( source.Name, ++nameNumber );
        }

        return source with { Id = id, Name = name };
    }

    private string CopyName( string source, int number )
    {
        var suffix = _text.Boards.CopyName( "", number );
        var stem = DocumentNames
            .Prefix( source, BoardTemplateConfig.MaximumNameCharacters - suffix.Length )
            .TrimEnd( );

        return _text.Boards.CopyName( stem, number );
    }

    private static string CopyId( string source, int number )
    {
        var suffix = BoardsNames.CopySuffix;
        if ( number > 1 )
        {
            suffix += "-" + number.ToString( CultureInfo.InvariantCulture );
        }

        var stem = source[..Math.Min( source.Length, BoardTemplateConfig.IdLength - suffix.Length )].TrimEnd( '-' );

        return stem + suffix;
    }

    private sealed partial class GalleryEntry
    {
        private ConfirmAction? _delete;

        private Button MenuButton( )
        {
            var menu = new Button
            {
                Name = BoardsNames.GalleryPart( Id, BoardsNames.Menu ),
                Content = "⋯",
                Theme = CompanionTheme.Kit.SecondaryButton,
                Padding = new Thickness( CompanionTheme.Unit, 0 ),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness( 1.5 * CompanionTheme.Unit )
            };

            Avalonia.Automation.AutomationProperties.SetName( menu, _page._text.Boards.Actions );
            menu.Click += ( _, _ ) => ShowMenu( menu );

            return menu;
        }

        private void ShowMenu( Control target )
        {
            var menu = new MenuFlyout( );
            AddAction( menu, BoardsNames.Edit, _page._text.Boards.Edit, ( ) => _page.Select( this, focusName: true ) );
            AddAction( menu, BoardsNames.Duplicate, _page._text.Boards.Duplicate, ( ) => _page.Duplicate( this ) );
            if ( _page._document.Config.Boards.Start != Id )
            {
                AddAction( menu, BoardsNames.UseStart, _page._text.Boards.UseStart, ( ) =>
                {
                    _page.Update( boards => boards with { Start = Id } );
                    _page.ShowStart( );
                } );
            }

            if ( Shipped is not null && Card is not null )
            {
                AddAction( menu, BoardsNames.Reset, _page._text.Boards.ResetBuiltIn, ( ) => _page.Remove( Card ) );
            }
            else if ( Shipped is null )
            {
                AddAction( menu, BoardsNames.Remove, _page._text.Boards.Delete, AskDelete );
            }

            FlyoutBase.SetAttachedFlyout( target, menu );
            menu.ShowAt( target );
        }

        private void AddAction( MenuFlyout menu, string name, string label, Action action )
        {
            var item = new MenuItem { Name = BoardsNames.GalleryPart( Id, name ), Header = label };
            item.Click += ( _, _ ) => action( );
            menu.Items.Add( item );
        }

        private void BuildConfirmation( )
        {
            if ( Shipped is not null || Card is null )
            {
                return;
            }

            _delete = new ConfirmAction( _page._text.Controls, BoardsNames.GalleryPart( Id, BoardsNames.Remove ),
                _page._text.Boards.Delete, _page._text.Boards.DeleteTemplate, SettingsTheme.ControlHeight, ( ) => _page.Remove( Card ),
                destructive: true, returnFocus: _select );
            _delete.Prompt.Padding = new Thickness( CompanionTheme.Unit );
            _delete.Prompt.PropertyChanged += ( _, args ) =>
            {
                if ( args.Property == Visual.IsVisibleProperty && !_delete.IsAsking )
                {
                    _content.IsVisible = true;
                }
            };

            View.Child = null;
            View.Child = new Grid { Children = { _content, _delete.Prompt } };
        }

        private void AskDelete( )
        {
            _page.Withdraw( );
            if ( _delete is null )
            {
                return;
            }

            _delete.Question = _page._text.Boards.DeleteQuestion( Value.Name );
            _page._confirmationStamp = SettingsDefaults.Stamp( _page._document.Config );
            _content.IsVisible = false;
            _delete.Ask( );
        }

        internal void Withdraw( ) => _delete?.Withdraw( );
    }
}
