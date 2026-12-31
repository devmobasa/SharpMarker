using System.Collections.Immutable;
using Wayscriber.Domain;

namespace Wayscriber.Interaction.Commands;

/// <summary>
/// Precomputed facts about the current selection in a scene, cached per <c>(Scene.Shapes, Selection, Kinds)</c> so availability
/// checks across toolbars, menus and the command palette run in O(1) without scanning the scene.
/// </summary>
internal sealed record SelectionSummary(
    int SelectedCount,
    int EditableCount,
    bool HasAnyGroup,
    bool HasEditableGroup,
    int ArrangeItemCount,
    bool HasSingleText,
    bool HasUnlockedSelected,
    bool HasSingleImage )
{
    internal static SelectionSummary Empty { get; } = new( 0, 0, false, false, 0, false, false, false );

    internal static SelectionSummary Compute( SceneIndex index, ImmutableArray<ShapeId> selection, ShapeKindRegistry kinds )
    {
        if ( selection.IsDefaultOrEmpty )
        {
            return Empty;
        }

        if ( selection.Length == 1 )
        {
            return ComputeSingle( index, selection[0], kinds );
        }

        return ComputeMany( index, selection, kinds );
    }

    private static SelectionSummary ComputeSingle( SceneIndex index, ShapeId id, ShapeKindRegistry kinds )
    {
        if ( !index.TryGet( id, out var shape ) || shape is null )
        {
            return Empty;
        }

        var hasGroup = shape.Group is not null;
        var editable = !shape.Locked && (shape.Group is not { } group || !HasLockedMember( index.Source, group ));
        var capabilities = kinds
            .For( shape )
            .Capabilities;

        return new(
            SelectedCount: 1,
            EditableCount: editable ? 1 : 0,
            HasAnyGroup: hasGroup,
            HasEditableGroup: editable && hasGroup,
            ArrangeItemCount: 1,
            HasSingleText: capabilities.HasFlag( ShapeCapabilities.Text ),
            HasUnlockedSelected: !shape.Locked,
            HasSingleImage: capabilities.HasFlag( ShapeCapabilities.Image ) );
    }

    private static SelectionSummary ComputeMany( SceneIndex index, ImmutableArray<ShapeId> selection, ShapeKindRegistry kinds )
    {
        var seen = new HashSet<ShapeId>( selection.Length );
        var matched = new List<Shape>( selection.Length );
        HashSet<GroupId>? unlockedGroups = null;
        var hasAnyGroup = false;
        var hasUnlockedSelected = false;
        var editableWithoutGroups = 0;
        foreach ( var id in selection )
        {
            if ( !seen.Add( id ) || !index.TryGet( id, out var shape ) || shape is null )
            {
                continue;
            }

            matched.Add( shape );
            if ( !shape.Locked )
            {
                hasUnlockedSelected = true;
                if ( shape.Group is { } group )
                {
                    unlockedGroups ??= [];
                    unlockedGroups.Add( group );
                }
                else
                {
                    editableWithoutGroups++;
                }
            }

            if ( shape.Group is not null )
            {
                hasAnyGroup = true;
            }
        }

        if ( matched.Count == 0 )
        {
            return Empty;
        }

        var hasSingleText = matched.Count == 1 && kinds
            .For( matched[0] )
            .Capabilities.HasFlag( ShapeCapabilities.Text );

        if ( !hasAnyGroup )
        {
            return new(
                SelectedCount: matched.Count,
                EditableCount: editableWithoutGroups,
                HasAnyGroup: false,
                HasEditableGroup: false,
                ArrangeItemCount: matched.Count,
                HasSingleText: hasSingleText,
                HasUnlockedSelected: hasUnlockedSelected,
                HasSingleImage: false );
        }

        return SummarizeGrouped( index.Source, matched, unlockedGroups, editableWithoutGroups, hasSingleText, hasUnlockedSelected );
    }

    private static SelectionSummary SummarizeGrouped( ImmutableArray<Shape> source, List<Shape> matched, HashSet<GroupId>? unlockedGroups,
        int editableWithoutGroups, bool hasSingleText, bool hasUnlockedSelected )
    {
        var lockedGroups = unlockedGroups is null ? null : FindLockedGroups( source, unlockedGroups );
        var editableCount = editableWithoutGroups;
        var hasEditableGroup = false;
        var arrangeItems = new HashSet<Guid>( matched.Count );
        foreach ( var shape in matched )
        {
            arrangeItems.Add( shape.Group is { } itemGroup ? itemGroup.Value : shape.Id.Value );
            if ( !shape.Locked && shape.Group is { } group && (lockedGroups is null || !lockedGroups.Contains( group )) )
            {
                editableCount++;
                hasEditableGroup = true;
            }
        }

        return new(
            SelectedCount: matched.Count,
            EditableCount: editableCount,
            HasAnyGroup: true,
            HasEditableGroup: hasEditableGroup,
            ArrangeItemCount: arrangeItems.Count,
            HasSingleText: hasSingleText,
            HasUnlockedSelected: hasUnlockedSelected,
            HasSingleImage: false );
    }

    private static bool HasLockedMember( ImmutableArray<Shape> shapes, GroupId group )
    {
        foreach ( var shape in shapes )
        {
            if ( shape.Locked && shape.Group == group )
            {
                return true;
            }
        }

        return false;
    }

    private static HashSet<GroupId>? FindLockedGroups( ImmutableArray<Shape> shapes, HashSet<GroupId> candidates )
    {
        HashSet<GroupId>? locked = null;
        foreach ( var shape in shapes )
        {
            if ( shape.Locked && shape.Group is { } group && candidates.Contains( group ) )
            {
                locked ??= [];
                locked.Add( group );
                if ( locked.Count == candidates.Count )
                {
                    break;
                }
            }
        }

        return locked;
    }
}

/// <summary>Caches the current page's <see cref="SceneIndex"/> and <see cref="SelectionSummary"/> in one slot on <c>AppState</c>.</summary>
internal sealed class SelectionSummaryCache
{
    private SceneIndex? _index;

    private ImmutableArray<Shape> _summaryShapes;

    private ImmutableArray<ShapeId> _summarySelection;

    private ShapeKindRegistry? _summaryKinds;

    private SelectionSummary? _summary;

    internal SceneIndex IndexFor( Scene scene ) => _index = SceneIndex.For( scene, _index );

    internal SelectionSummary Get( Scene scene, ImmutableArray<ShapeId> selection, ShapeKindRegistry kinds )
    {
        if ( selection.IsDefaultOrEmpty )
        {
            return SelectionSummary.Empty;
        }

        if ( _summary is not null &&
             _summaryShapes == scene.Shapes &&
             _summarySelection == selection &&
             ReferenceEquals( _summaryKinds, kinds ) )
        {
            return _summary;
        }

        var summary = SelectionSummary.Compute( IndexFor( scene ), selection, kinds );
        _summaryShapes = scene.Shapes;
        _summarySelection = selection;
        _summaryKinds = kinds;
        _summary = summary;

        return summary;
    }
}

/// <summary>Resolves selected shapes through <see cref="SceneIndex"/> instead of scanning the whole scene per selection id.</summary>
internal static class SelectionLookup
{
    /// <summary>Selected shapes resolved in selection order via <paramref name="index"/>, for order-independent callers.</summary>
    internal static IEnumerable<Shape> Shapes( SceneIndex index, ImmutableArray<ShapeId> selection )
    {
        if ( selection.IsDefaultOrEmpty )
        {
            yield break;
        }

        foreach ( var id in selection )
        {
            if ( index.TryGet( id, out var shape ) && shape is not null )
            {
                yield return shape;
            }
        }
    }

    /// <summary>Selected shapes in scene z-order without quadratic <c>Selection.Contains</c> scans.</summary>
    internal static IEnumerable<Shape> Ordered( SceneIndex index, ImmutableArray<ShapeId> selection )
    {
        if ( selection.IsDefaultOrEmpty )
        {
            yield break;
        }

        if ( selection.Length == 1 )
        {
            if ( index.TryGet( selection[0], out var single ) && single is not null )
            {
                yield return single;
            }

            yield break;
        }

        var selected = new HashSet<ShapeId>( selection );
        foreach ( var shape in index.Source )
        {
            if ( selected.Contains( shape.Id ) )
            {
                yield return shape;
            }
        }
    }
}
