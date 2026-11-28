using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>Boards and their pages: switching, page edits within a board, and the rules a document with boards keeps.</summary>
public sealed partial class BoardTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    public static TheoryData<string> Breaches =>
    [
        "no overlay", "transparent overlay", "orphan page", "picture on overlay", "duplicate board",
        "bad slug", "stale active page", "empty board with a page", "overlay without pages", "deleted board page elsewhere", "bad paper",
        "too many boards"
    ];
}
