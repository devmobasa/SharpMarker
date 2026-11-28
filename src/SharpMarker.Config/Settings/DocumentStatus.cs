using System.Collections.Immutable;

namespace SharpMarker.Config;

public enum DocumentStatusKind
{
    Loading, Loaded, LoadedWithIssues, Unsaved, Saved, SavedSnapshot, ReloadBlocked, ReloadSuperseded,
    LoadRequired, ReadFailed, UnsupportedSchema, WriteBlocked, ValidationFailed, SaveFailed
}

public enum DocumentValidationKind
{
    UnsupportedLibrary, InvalidPreset, InvalidPalette, SlotCount, InvalidSlot, InvalidPolygonDefaults, InvalidToolSnapshot
}

public static class DocumentStatusLimits
{
    public const int MaximumShownIssues = 8;
}

/// <summary>A document's state and arguments. The receiving window formats them with its selected text.</summary>
public sealed record DocumentStatus( DocumentStatusKind Kind, SettingsError? Error = null )
{
    public bool IsStyleLibrary { get; init; }

    public bool IsWrite { get; init; }

    public string? FileName { get; init; }

    public DocumentValidationKind? Validation { get; init; }

    public int ExpectedSlots { get; init; }

    public ImmutableArray<ConfigIssue> ConfigIssues { get; init; } = [];

    public ImmutableArray<BindingIssue> BindingIssues { get; init; } = [];

    public bool IsRoutine => Kind is DocumentStatusKind.Loading or DocumentStatusKind.Loaded or DocumentStatusKind.Unsaved or DocumentStatusKind.Saved;

    public bool IsFailure => Kind is DocumentStatusKind.ReadFailed or DocumentStatusKind.UnsupportedSchema or
        DocumentStatusKind.WriteBlocked or DocumentStatusKind.SaveFailed;
}
