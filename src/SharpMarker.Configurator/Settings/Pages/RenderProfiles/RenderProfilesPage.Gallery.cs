using System.Collections.Immutable;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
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
            var duplicate = Button( DuplicatePrefix + id, _text.Profiles.Duplicate, ( ) => Duplicate( id ) );
            duplicate.HorizontalAlignment = HorizontalAlignment.Left;
            AutomationProperties.SetName( duplicate, _text.Controls.Named( _text.Profiles.Duplicate, _text.Profiles.BuiltIns[id] ) );
            ToolTip.SetTip( duplicate, _text.Profiles.BuiltIn );
            content.Children.Add( duplicate );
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
        var mappings = source?.Mappings ?? StylePreviewRenderer.ProfileMappings( id, _palette( ).Distinct( StringComparer.OrdinalIgnoreCase ) );
        var profile = new RenderProfileConfig { Id = FreeCopyId( id ), Name = _text.Profiles.CopyName( name ), Mappings = mappings };
        Update( config => config with { Profiles = config.Profiles.Add( profile ) } );
        AddCard( profile, editing: true );
    }

    private string FreeCopyId( string id )
    {
        var number = 1;
        var next = id + CopySuffix;
        while ( _document.Config.RenderProfiles.Contains( next ) )
        {
            next = id + CopySuffix + (++number).ToString( CultureInfo.InvariantCulture );
        }

        return next;
    }

    private const string CopySuffix = "-copy";

    /// <summary>Puts an Undo where a deleted card was, which puts the profile back among whatever the settings hold by then.</summary>
    private void OfferUndo( ProfileCard card, DeletedProfile deleted, int position )
    {
        var undo = Button( card.View.Name + UndoSuffix, _text.Profiles.Undo, ( ) => { } );
        undo.Click += ( _, _ ) => PutBack( card, deleted, undo );
        _cards.Children.Insert( Math.Min( position, _cards.Children.Count ), undo );
    }

    private void PutBack( ProfileCard card, DeletedProfile deleted, Button undo )
    {
        if ( !_current( ) )
        {
            return;
        }

        var place = _cards.Children.IndexOf( undo );
        var index = _editors.Count( editor => _cards.Children.IndexOf( editor.View ) < place );
        if ( _document.Config.RenderProfiles.Contains( deleted.Profile.Id ) )
        {
            // Another profile has taken the id since, so this one comes back under a free one, in a card that shows it.
            deleted = deleted with { Profile = deleted.Profile with { Id = FreeCopyId( deleted.Profile.Id ) } };
            card = new ProfileCard( this, deleted.Profile, _made++ );
        }

        Update( deleted.PutBack( index ) );
        _editors.Add( card );
        _cards.Children[place] = card.View;
        card.ShowActive( ActiveProfile( ) );
        RefreshPreviews( );
    }

    /// <summary>A deleted profile, and whether it was the starting and the export profile.</summary>
    private sealed record DeletedProfile( RenderProfileConfig Profile, bool Active, bool Export )
    {
        /// <summary>The edit that puts the profile back, also as a starting or export profile when nothing has been chosen since.</summary>
        internal Func<RenderProfilesConfig, RenderProfilesConfig> PutBack( int index ) => config => config with
        {
            Profiles = config.Profiles.Insert( Math.Min( index, config.Profiles.Length ), Profile ),
            Active = Active && config.Active == RenderProfileNames.Normal ? Profile.Id : config.Active,
            ExportProfile = Export && config.ExportProfile is null ? Profile.Id : config.ExportProfile
        };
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
