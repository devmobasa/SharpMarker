using SharpMarker.Config;

namespace SharpMarker.App;

/// <summary>The tray's own actions, which no catalogue command names but one; the menu builds them and the owner thread handles them.</summary>
internal static class TrayActionNames
{
    internal const string AnswerQuestion = "answer_question";

    internal const string CopyScreenshot = "copy_recent_screenshot";

    internal const string RevealScreenshot = "reveal_recent_screenshot";

    internal const string OpenConfigFile = "open_config_file";

    /// <summary>The palette's Open log folder command asks the host for this same link.</summary>
    internal const string OpenLogFolder = CommandNames.OpenLogFolder;

    internal const string OpenReleasePage = "open_release_page";

    internal const string Stop = "stop";

    internal const string Toggle = "toggle";
}
