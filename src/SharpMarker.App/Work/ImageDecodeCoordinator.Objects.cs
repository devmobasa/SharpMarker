using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.App;

/// <summary>The images of the objects shown, followed as what is shown changes, and their decodes admitted one at a time.</summary>
internal sealed partial class ImageDecodeCoordinator
{
    /// <summary>The shown shapes, the pages other monitors keep or the document they come from changed since the images were gathered.</summary>
    private bool HasShownChanged( ImmutableArray<Shape> shown, Session session ) => _objectSource != shown ||
                                                                               !ReferenceEquals( _viewPagesSource, session.ViewPages ) ||
                                                                               !ReferenceEquals( _documentSource, session.Document );

    /// <summary>The shapes of the pages other monitors keep, whose images those monitors paint.</summary>
    private static IEnumerable<Shape> PagesKeptByViews( AppState state ) => state
        .Session.ViewPages.Values.Distinct( )
        .SelectMany( page => state.Session.Document.Scenes.FirstOrDefault( scene => scene.Id == page )?.Shapes ?? [] );

    /// <summary>The picture backgrounds of the pages other monitors keep, decoded as objects are, since only the active page's is a background.</summary>
    private static IEnumerable<AssetId> PicturesKeptByViews( AppState state ) => state
        .Session.ViewPages.Values.Distinct( )
        .Select( page => state.Session.Document.Scenes.FirstOrDefault( scene => scene.Id == page ) )
        .Select( scene => scene is null ? null : state.Session.Document.BackdropOf( scene ).Picture?.Asset )
        .OfType<AssetId>( );

    /// <summary>Follows the scene's object images and admits one object decode at a time while the overlay is shown.</summary>
    internal void ScheduleObjects( )
    {
        var state = _controller.State;

        // The images shown: a replay's frame may show an image the scene no longer has, and other monitors may show pages of their own.
        var shown = state.ShownScene.Shapes;
        if ( HasShownChanged( shown, state.Session ) )
        {
            _objectSource = shown;
            _viewPagesSource = state.Session.ViewPages;
            _documentSource = state.Session.Document;
            GatherShownImages( state, shown );
            if ( !IsFollowing( _gatheredAssets ) )
            {
                FollowGatheredImages( );
            }
        }

        if ( _queuedObjects.Count == 0 )
        {
            _objectRetryAt = null;

            return;
        }

        if ( !_shown( ) || _objectFlight is not null || _objectRetryAt is { } due && _time.GetTimestamp( ) < due )
        {
            return;
        }

        _objectRetryAt = null;
        Admit( OperationSlot.ObjectDecode, _queuedObjects.First( ) );
    }

    /// <summary>
    /// Gathers the images shown into the reused set: those of the image shapes shown and of the pages other monitors keep, and those pages'
    /// pictures. Only kinds that hold an image are asked for their assets, so a scene of strokes costs one lookup a shape and no allocation.
    /// </summary>
    private void GatherShownImages( AppState state, ImmutableArray<Shape> shown )
    {
        _gatheredAssets.Clear( );
        foreach ( var shape in shown )
        {
            AddImage( state, shape );
        }

        if ( state.Session.ViewPages.IsEmpty )
        {
            return;
        }

        foreach ( var shape in PagesKeptByViews( state ) )
        {
            AddImage( state, shape );
        }

        _gatheredAssets.UnionWith( PicturesKeptByViews( state ) );
    }

    private void AddImage( AppState state, Shape shape )
    {
        var kind = state.Kinds.For( shape );
        if ( !kind.Capabilities.HasFlag( ShapeCapabilities.Image ) )
        {
            return;
        }

        foreach ( var asset in kind
                     .Inspect( shape, state.Session.Document.Assets )
                     .Assets )
        {
            _gatheredAssets.Add( asset );
        }
    }

    /// <summary>Whether these are the images already followed.</summary>
    private bool IsFollowing( HashSet<AssetId> assets )
    {
        if ( assets.Count != _objectAssets.Count )
        {
            return false;
        }

        foreach ( var asset in assets )
        {
            if ( !_objectAssets.Contains( asset ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Follows the gathered images in place of the ones followed: new ones are queued, and those no longer shown let go.</summary>
    private void FollowGatheredImages( )
    {
        var previous = _objectAssets;
        _objectAssets = _gatheredAssets;
        _gatheredAssets = previous;
        foreach ( var asset in _objectAssets )
        {
            if ( !previous.Contains( asset ) )
            {
                _queuedObjects.Add( asset );
            }
        }

        _queuedObjects.IntersectWith( _objectAssets );
        _missingObjects.IntersectWith( _objectAssets );
        foreach ( var stale in _objectPixels
                     .Keys.Where( id => !_objectAssets.Contains( id ) )
                     .ToArray( ) )
        {
            _objectPixels.Remove( stale );
        }
    }
}
