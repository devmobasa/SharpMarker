using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The pictures whose pixels came or changed since the last frame, and what shows them. Only that is painted again: painting the whole page
/// for each would ask again for every picture that the image budget had let go meanwhile, and never finish.
/// </summary>
internal sealed class PictureArrivals
{
    private readonly HashSet<AssetId> _assets = [];

    /// <summary>Whether every image is to be looked up again, as after a change of colours.</summary>
    private bool _all;

    internal bool IsEmpty => !_all && _assets.Count == 0;

    /// <summary>Takes one picture whose pixels came, or every picture.</summary>
    internal void Add( AssetId? asset )
    {
        if ( asset is { } id )
        {
            _assets.Add( id );
        }
        else
        {
            _all = true;
        }
    }

    /// <summary>
    /// Whether what lies behind the whole page changed: its picture, or a frozen desktop, of which a filter near the edge of the monitor reads
    /// the neighbours' too.
    /// </summary>
    internal bool ChangeBackground( Backdrop background, Viewport viewport )
    {
        if ( _all || background.Picture is { } picture && _assets.Contains( picture.Asset ) )
        {
            return true;
        }

        if ( _assets.Count == 0 || viewport.Frozen is not { } frozen )
        {
            return false;
        }

        foreach ( var tile in frozen.Tiles )
        {
            if ( _assets.Contains( tile.Asset ) )
            {
                return true;
            }
        }

        return _assets.Contains( frozen.Asset );
    }

    /// <summary>Whether a node above the document, or a shape, shows a picture that came. A thumbnail may show any picture of its page.</summary>
    internal bool AreShownBy( object? payload ) => payload switch
    {
        ImageShape image => _assets.Contains( image.Asset ),
        ImageCropVisual crop => _assets.Contains( crop.Original.Asset ),
        SceneThumbnailVisual => !IsEmpty,
        _ => false
    };

    internal void Clear( )
    {
        _assets.Clear( );
        _all = false;
    }
}
