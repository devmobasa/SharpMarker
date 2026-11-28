using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

/// <summary>Adding, naming, pinning, ordering, deleting and restoring boards, and moving and copying pages between them.</summary>
public sealed partial class BoardManagementTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );
}
