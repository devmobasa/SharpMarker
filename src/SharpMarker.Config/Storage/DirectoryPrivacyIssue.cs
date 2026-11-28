namespace SharpMarker.Config.Storage;

/// <summary>A state path that resolves into a shared directory whose permissions must remain unchanged.</summary>
public sealed record DirectoryPrivacyIssue( string ResolvedPath );
