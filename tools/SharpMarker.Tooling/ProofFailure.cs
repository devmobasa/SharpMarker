namespace SharpMarker.Tooling;

/// <summary>A proof saw something other than what it requires.</summary>
public sealed class ProofFailure( string message ) : Exception( message );
