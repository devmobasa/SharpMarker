using SharpMarker.Config;

namespace SharpMarker.Services.Styles;

/// <summary>A style-library validation refusal, independent of its display language.</summary>
public sealed record StyleLibraryProblem( DocumentValidationKind Kind, int ExpectedSlots = 0 );

/// <summary>Preserves the store's exception boundary while carrying the validation identity to its document.</summary>
internal sealed class StyleLibraryValidationException( StyleLibraryProblem problem, string diagnostic ) : ArgumentException( diagnostic )
{
    internal StyleLibraryProblem Problem { get; } = problem;
}
