using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

/// <summary>Selection text follows committed geometry, not notices, pointer motion or tool previews.</summary>
internal sealed class StatusSelection
{
    private ImmutableArray<Shape> _shapes;

    private ImmutableArray<ShapeId> _ids;

    private ImmutableDictionary<AssetId, AssetInfo>? _assets;

    private StatusSegment? _segment;

    private string? _language;

    internal void Clear( )
    {
        _shapes = default;
        _ids = default;
        _assets = null;
        _segment = null;
    }

    internal StatusSegment? For( AppState state, UiText text )
    {
        if ( !state.StatusBarOptions.ShowStatusSelectionInfo || state.Selection.IsEmpty )
        {
            Clear( );

            return null;
        }

        var shapes = state.Scene.Shapes;
        var ids = state.Selection;
        var assets = state.Session.Document.Assets;
        if ( shapes == _shapes && ids == _ids && ReferenceEquals( assets, _assets ) && _language == text.Language )
        {
            return _segment;
        }

        _shapes = shapes;
        _ids = ids;
        _assets = assets;
        _language = text.Language;
        var selected = ids.ToHashSet( );
        var targets = shapes.Where( shape => selected.Contains( shape.Id ) );
        if ( state.Kinds.SelectionBounds( targets, state.ShapeContext ) is not { } bounds )
        {
            _segment = null;

            return null;
        }

        _segment = new( text.Status.Selection( ids.Length, bounds.Width, bounds.Height ) );

        return _segment;
    }
}
