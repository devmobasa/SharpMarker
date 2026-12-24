using System.Collections.Frozen;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

public sealed partial class SavedSessionsText
{
    public static SavedSessionsText English { get; } = new( )
    {
        Title = "Saved sessions",
        Refresh = "Refresh",
        Hint = "Rename, Reveal file and Forget change only the recent list. Clear saved data keeps a recovery copy beside the session, " +
               "then removes its files.",
        Loading = "Loading sessions…",
        Empty = "No named sessions in the recent list yet.",
        Working = "Working…",
        DisplayName = "Display name",
        SaveName = "Save name",
        DuplicateTarget = "Duplicate target path",
        Duplicate = "Duplicate",
        MoveTarget = "Move target path",
        Move = "Move",
        Reveal = "Reveal file",
        Forget = "Forget",
        Clear = "Clear saved data",
        ClearTools = "Clear tool state",
        ConfirmClear = "Confirm clear",
        Cancel = "Cancel",
        Never = "Never",
        NoSavedFiles = "No saved files",
        ArtifactSeparator = ", ",
        ArtifactWords = Array.AsReadOnly<string>( ["primary", "backup", "damaged copy", "images"] ),
        Errors = new Dictionary<SessionLibraryError, string>
        {
            [SessionLibraryError.NotInCatalogue] = "The session is no longer in the recent list.",
            [SessionLibraryError.InUse] = "Wayscriber has this session or its destination open; close it there first.",
            [SessionLibraryError.InvalidName] = "Use a name of 1–64 characters without control characters.",
            [SessionLibraryError.InvalidTarget] = "Choose another destination, in a folder that exists.",
            [SessionLibraryError.DestinationExists] = "A session already exists at that destination.",
            [SessionLibraryError.Missing] = "The session file is missing.",
            [SessionLibraryError.Unreadable] = "The saved session or one of its images is damaged or missing; it was left as it is.",
            [SessionLibraryError.TooLarge] = "The session file would be larger than Max file size in the session settings.",
            [SessionLibraryError.Failed] = "The session files could not be changed.",
            [SessionLibraryError.CatalogueFailed] = "The recent list could not be read or written."
        }.ToFrozenDictionary( ),
        TimesFormat = "Created {0} · last opened {1} · last saved {2}",
        ArtifactsFormat = "{0} · {1}",
        BytesFormat = "{0} B",
        KibibytesFormat = "{0:0.0} KiB",
        MebibytesFormat = "{0:0.0} MiB",
        ConfirmPromptFormat = "Clear saved data for {0}? A recovery copy is kept beside it.",
        ConfirmToolsPromptFormat = "Reset saved tools for {0} to configuration defaults? Boards, pages and history are preserved.",
        ClearedToolsFormat = "Reset saved tools for {0}; boards, pages and history were preserved.",
        RenamedFormat = "Renamed session to {0}.",
        ForgotFormat = "Removed {0} from the recent list; no files were changed.",
        DuplicatedFormat = "Duplicated {0} to {1}.",
        MovedFormat = "Moved {0} to {1}.",
        ClearedFormat = "Cleared saved data for {0}; the recovery copy is {1}.",
        NothingSavedFormat = "No saved data found for {0}.",
        RevealedFormat = "Opened folder for {0}.",
        FolderMissingFormat = "Session folder does not exist: {0}",
        RevealFailedFormat = "Could not open the folder for {0}.",
        PartialFormat = "{0} Some cleanup or recent-list bookkeeping did not finish.",
        UnconfirmedPublicationFormat = "The files changed but may not be saved durably. Check the saved copy before retrying: {0}"
    };
}
