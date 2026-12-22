namespace SharpMarker.Config.Storage;

/// <summary>
/// The largest file each storage reader admits, checked on the opened descriptor before a buffer exists.
/// These are separate from the image limits: they bound JSON documents, not encoded pixels.
/// </summary>
public static class StorageLimits
{
    private const long Mebibyte = 1024 * 1024;

    /// <summary>
    /// A session root, its backup or a set-aside copy: 128 MiB. A measured 10,000-stroke session, 100 points with pressure
    /// per stroke and 50 undoable draws, encodes to 34.5 MB, so this is 3.9 times that. Saving refuses a larger root.
    /// </summary>
    public const long SessionRootBytes = 128 * Mebibyte;

    /// <summary><c>config.json</c> or a selected custom profile: 1 MiB.</summary>
    public const long ConfigBytes = 1 * Mebibyte;

    /// <summary><c>ui.json</c>, the remembered toolbar state: 1 MiB.</summary>
    public const long UiPreferencesBytes = 1 * Mebibyte;

    /// <summary><c>styles.json</c>, at most 64 presets and 64 palettes: 4 MiB.</summary>
    public const long StyleLibraryBytes = 4 * Mebibyte;

    /// <summary><c>settings-draft.json</c>, the unsaved edits of both files above with every value written out: 8 MiB.</summary>
    public const long SettingsDraftBytes = 8 * Mebibyte;

    /// <summary><c>onboarding.json</c>, where the first-run tour stands and how many tips were shown: 64 KiB.</summary>
    public const long OnboardingBytes = 64 * 1024;

    /// <summary>
    /// Small journals and markers: <c>sessions.json</c>, the <c>.copy</c> admission record and an asset folder's
    /// <c>.owner</c> marker: 1 MiB.
    /// </summary>
    public const long JournalBytes = 1 * Mebibyte;
}

/// <summary>A storage file larger than the limit its reader admits. The reader leaves the file in place for recovery.</summary>
/// <param name="size">How large the file would be, when a write is refused before it starts.</param>
public sealed class FileTooLargeException( string path, long limit, long? size = null ) : IOException( Describe( path, limit, size ) )
{
    public string FilePath { get; } = path;

    public long Limit { get; } = limit;

    public long? Size { get; } = size;

    private static string Describe( string path, long limit, long? size )
    {
        var measured = size is { } bytes ? $" with {bytes} bytes" : "";

        return $"Storage file exceeds its {limit}-byte limit{measured}: {path}";
    }
}
