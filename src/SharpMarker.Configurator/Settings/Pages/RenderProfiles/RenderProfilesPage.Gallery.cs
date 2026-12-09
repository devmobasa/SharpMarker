using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private const double ProfilePreviewHeight = 144;

    private const string PreviewPrefix = "profile_preview_";

    private const string DuplicatePrefix = "profile_duplicate_";

    private readonly Func<StylePreviewRenderer>? _renderer;

    private readonly Func<IEnumerable<string>> _palette;

    private readonly List<(StylePreviewImage Image, Func<string> Id)> _previews = [];

    private StylePreviewRenderer? _ownedRenderer;

    private StylePreviewRenderer Renderer => _renderer?.Invoke( ) ?? (_ownedRenderer ??= new( ));

    private void AddBuiltIns( )
    {
        foreach ( var id in new[] { RenderProfileNames.Normal, RenderProfileNames.Print, RenderProfileNames.HighContrast } )
        {
            var content = new StackPanel { Spacing = CompanionTheme.Unit };
            var choice = PickProfile( ProfilePickPrefix + id, _text.Profiles.BuiltIns[id], ( ) => id );
            var swatches = new ColorSwatchStrip { Name = ProfileSwatchesPrefix + id };
            _builtIns.Add( id, (choice, swatches) );
            content.Children.Add( choice );
            content.Children.Add( Preview( id ) );
            content.Children.Add( swatches );
            var actions = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
            actions.Children.Add( Button( EditBuiltInPrefix + id, _text.Profiles.Edit, ( ) => Duplicate( id ) ) );
            actions.Children.Add( Button( DuplicatePrefix + id, _text.Profiles.Duplicate, ( ) => Duplicate( id ) ) );
            var delete = Button( DeleteBuiltInPrefix + id, _text.Profiles.RemoveProfile, ( ) => { } );
            delete.IsEnabled = false;
            ToolTip.SetTip( delete, _text.Profiles.BuiltIn );
            actions.Children.Add( delete );
            content.Children.Add( actions );
            _cards.Children.Add( ProfileCardBorder( content ) );
        }

        ShowBuiltInSwatches( );
    }

    private static Border ProfileCardBorder( StackPanel content )
    {
        var card = SettingsLayout.Card( content );
        card.Padding = new Thickness( 2 * CompanionTheme.Unit );

        return card;
    }

    private const string EditBuiltInPrefix = "profile_edit_";

    private const string DeleteBuiltInPrefix = "profile_delete_";

    private StylePreviewImage Preview( string id, Func<string>? currentId = null )
    {
        currentId ??= ( ) => id;
        var image = new StylePreviewImage( PreviewPrefix + id,
            ( width, height, scale ) => Renderer.RenderProfile( currentId( ), _document.Config, width, height, scale, _text.Previews ), _ => { } )
        { Height = ProfilePreviewHeight };

        ShowPreview( image, currentId( ) );
        _previews.Add( (image, currentId) );

        return image;
    }

    private void ShowPreview( StylePreviewImage image, string id )
    {
        var config = _document.Config;
        var custom = config.RenderProfiles.Profiles.FirstOrDefault( profile => profile.Id == id );
        var scene = StylePreviewRenderer.ProfileSceneKey( config.Drawing );

        image.Show( (scene, RenderProfileNames.BuiltIn( id ), custom?.Mappings ?? []) );
    }

    private void RefreshPreviews( )
    {
        foreach ( var (image, id) in _previews )
        {
            ShowPreview( image, id( ) );
        }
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
            card.ShowActive( ActiveProfile( ) );
            RefreshPreviews( );
        } );
        undo.Click += ( _, _ ) => _cards.Children.Remove( undo );
        _cards.Children.Insert( Math.Min( position, _cards.Children.Count ), undo );
    }

    private const string UndoSuffix = "_undo";

    public void Dispose( )
    {
        foreach ( var (image, _) in _previews )
        {
            image.Dispose( );
        }

        _previews.Clear( );
        _ownedRenderer?.Dispose( );
    }
}
