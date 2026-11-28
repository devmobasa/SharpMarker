using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Find;

internal sealed record TextMatch( SceneId Page, ShapeId Shape, string Text, Rect2 Bounds );

/// <summary>Text and reading bounds are computed once for each changed page, never for each query character.</summary>
internal sealed class PageTextIndex
{
    private sealed record Page( ImmutableArray<Shape> Shapes, ImmutableArray<TextMatch> Entries );

    private readonly Dictionary<SceneId, Page> _pages = [];

    private ImmutableArray<Board> _boards;

    private ImmutableArray<Scene> _scenes;

    internal ImmutableArray<TextMatch> Entries { get; private set; } = [];

    internal bool Refresh( AppState state )
    {
        var document = state.Session.Document;
        if ( _boards == document.Boards && _scenes == document.Scenes )
        {
            return false;
        }

        _boards = document.Boards;
        _scenes = document.Scenes;
        var live = new HashSet<SceneId>( );
        var entries = ImmutableArray.CreateBuilder<TextMatch>( );
        foreach ( var scene in document.PagesByBoard( ) )
        {
            live.Add( scene.Id );
            if ( !_pages.TryGetValue( scene.Id, out var page ) || page.Shapes != scene.Shapes )
            {
                page = new( scene.Shapes, ReadPage( scene, state ) );
                _pages[scene.Id] = page;
            }

            entries.AddRange( page.Entries );
        }

        RemoveDeletedPages( live );
        Entries = entries.ToImmutable( );

        return true;
    }

    private void RemoveDeletedPages( HashSet<SceneId> live )
    {
        var removedPages = _pages.Keys
            .Where( id => !live.Contains( id ) )
            .ToArray( );

        foreach ( var removed in removedPages )
        {
            _pages.Remove( removed );
        }
    }

    private static ImmutableArray<TextMatch> ReadPage( Scene page, AppState state )
    {
        var entries = new List<TextMatch>( );
        foreach ( var shape in page.Shapes )
        {
            var text = ShapeText( shape, state );
            if ( text.Length > 0 )
            {
                entries.Add( new( page.Id, shape.Id, FindTextFold.Fold( text ), state.Kinds.WorldBounds( shape, state.ShapeContext ) ) );
            }
        }

        return PageReadingOrder.Order( entries, entry => entry.Bounds );
    }

    private static string ShapeText( Shape shape, AppState state )
    {
        var kind = state.Kinds.For( shape );
        if ( kind.Capabilities.HasFlag( ShapeCapabilities.Text ) )
        {
            return TextKind.Content( shape ).Text;
        }

        var inspection = kind.Inspect( shape, state.Session.Document.Assets );
        if ( inspection.CalloutNumber is { } number )
        {
            return number.ToString( CultureInfo.InvariantCulture );
        }

        return inspection.ArrowLabel?.ToString( CultureInfo.InvariantCulture ) ?? "";
    }
}
