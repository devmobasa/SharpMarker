using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// What one kind of settings file gives <see cref="SettingsDocument{T}"/>: the value before the first load, the bytes edits are compared
/// by, how an edit is kept, how the file is read, checked and written, and how the document's statuses are marked.
/// </summary>
public interface ISettingsDocumentPolicy<T> where T : class
{
    /// <summary>The value the document holds before its first load.</summary>
    T Initial { get; }

    /// <summary>The bytes values are compared by: two values with the same bytes are the same edit.</summary>
    byte[] Canonical( T value );

    /// <summary>The value an edit leaves, as the document keeps it.</summary>
    T Normalize( T edited );

    /// <summary>Reads the file away from the calling thread.</summary>
    Task<DocumentFile<T>> LoadAsync( );

    /// <summary>Why <paramref name="value"/> may not be saved, or <see langword="null"/> when it may.</summary>
    DocumentStatus? Validate( T value );

    /// <summary>Writes <paramref name="value"/> unless the file is no longer at <paramref name="expected"/>; the document calls it on a worker.</summary>
    SettingsWriteResult Save( T value, SettingsVersion expected );

    /// <summary>A status of this kind of document.</summary>
    DocumentStatus Status( DocumentStatusKind kind, SettingsError? error = null );
}

/// <summary>
/// The file as a <see cref="SettingsDocument{T}"/> last read or wrote it: the value it holds, the version a save must find there, the status
/// the document shows once it takes the file, and why a save may not replace it.
/// </summary>
public sealed record DocumentFile<T>( T Value, SettingsVersion? Version, DocumentStatus Status ) where T : class
{
    /// <summary>Why no save may replace the file, not even one that replaces a broken file: it has a newer schema or is a symbolic link.</summary>
    public DocumentStatus? Unsupported { get; init; }

    /// <summary>Why only a save that replaces a broken file may replace it: the file exists but cannot be read.</summary>
    public DocumentStatus? Broken { get; init; }

    /// <summary>What the file holds that could not be used as written; it stays true of the file through every edit of the value.</summary>
    public ImmutableArray<SettingsIssue> Issues { get; init; } = [];
}
