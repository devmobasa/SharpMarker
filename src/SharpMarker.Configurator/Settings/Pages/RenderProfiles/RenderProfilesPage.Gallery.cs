using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private const double ProfilePreviewHeight = 100;

    private const string PreviewPrefix = "profile_preview_";

    private const string DuplicatePrefix = "profile_duplicate_";

    private readonly Func<StylePreviewRenderer>? _renderer;

    private readonly Func<IEnumerable<string>> _palette;

    private readonly List<StylePreviewImage> _previews = [];

    private StylePreviewRenderer? _ownedRenderer;

    private StylePreviewRenderer Renderer => _renderer?.Invoke( ) ?? (_ownedRenderer ??= new( ));

    private void AddBuiltIns( )
    {
        foreach ( var id in new[] { RenderProfileNames.Normal, RenderProfileNames.Print, RenderProfileNames.HighContrast } )
        {
            var content = new StackPanel { Spacing = CompanionTheme.Unit };
            content.Children.Add( new TextBlock { Text = _text.Profiles.BuiltIns[id] } );
            content.Children.Add( Preview( id ) );
            var actions = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
            actions.Children.Add( Button( EditBuiltInPrefix + id, _text.Profiles.Edit, ( ) => Duplicate( id ) ) );
            actions.Children.Add( Button( DuplicatePrefix + id, _text.Profiles.Duplicate, ( ) => Duplicate( id ) ) );
            var delete = Button( DeleteBuiltInPrefix + id, _text.Profiles.RemoveProfile, ( ) => { } );
            delete.IsEnabled = false;
            ToolTip.SetTip( delete, _text.Profiles.BuiltIn );
            actions.Children.Add( delete );
            content.Children.Add( actions );
            _cards.Children.Add( SettingsLayout.Card( content ) );
        }
    }

    private const string EditBuiltInPrefix = "profile_edit_";

    private const string DeleteBuiltInPrefix = "profile_delete_";

    private StylePreviewImage Preview( string id, Func<string>? currentId = null )
    {
        var image = new StylePreviewImage( PreviewPrefix + id,
            ( width, height, scale ) => Renderer.RenderProfile( currentId?.Invoke( ) ?? id, _document.Config, width, height, scale, _text.Previews ), _ => { } )
        { Height = ProfilePreviewHeight };
        image.Show( _document.Config.RenderProfiles );
        _previews.Add( image );

        return image;
    }

    private void Duplicate( string id )
    {
        var source = _document.Config.RenderProfiles.Profiles.FirstOrDefault( profile => profile.Id == id );
        var name = source?.Name ?? _text.Profiles.BuiltIns[id];
        var number = 1;
        var next = id + CopySuffix;
        while ( _document.Config.RenderProfiles.Contains( next ) )
        {
            next = id + CopySuffix + (++number).ToString( CultureInfo.InvariantCulture );
        }

        var mappings = source?.Mappings ?? StylePreviewRenderer.ProfileMappings( id, _palette( ).Distinct( StringComparer.OrdinalIgnoreCase ) );
        var profile = new RenderProfileConfig { Id = next, Name = _text.Profiles.CopyName( name ), Mappings = mappings };
        Update( config => config with { Profiles = config.Profiles.Add( profile ) } );
        AddCard( profile, editing: true );
    }

    private const string CopySuffix = "-copy";

    private void OfferUndo( ProfileCard card, RenderProfilesConfig before, RenderProfilesConfig after, int position )
    {
        var undo = Button( card.View.Name + UndoSuffix, _text.Profiles.Undo, ( ) =>
        {
            if ( _document.Config.RenderProfiles != after )
            {
                return;
            }

            Update( _ => before );
            _editors.Add( card );
            _cards.Children.Insert( Math.Min( position, _cards.Children.Count ), card.View );
        } );
        undo.Click += ( _, _ ) => _cards.Children.Remove( undo );
        _cards.Children.Insert( Math.Min( position, _cards.Children.Count ), undo );
    }

    private const string UndoSuffix = "_undo";

    public void Dispose( )
    {
        foreach ( var image in _previews )
        {
            image.Dispose( );
        }

        _previews.Clear( );
        _ownedRenderer?.Dispose( );
    }
}
