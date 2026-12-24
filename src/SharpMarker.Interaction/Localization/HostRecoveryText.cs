using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>What the macOS and Windows hosts say about automatic recovery and the default session file.</summary>
public sealed partial class HostRecoveryText
{
    public required string Ready { get; init; }

    public required string ProfileUnavailable { get; init; }

    public required string Restoring { get; init; }

    public required string WillRetryFormat { get; init; }

    public required string WaitingForSettings { get; init; }

    public required string DefaultSessionUnavailableFormat { get; init; }

    public required string DefaultSessionUnusableFormat { get; init; }

    public required string DefaultSessionOwned { get; init; }

    public required string UnavailableFormat { get; init; }

    public required string EarlierWillBeArchived { get; init; }

    public required string Recovered { get; init; }

    public required string ReopenedDrawing { get; init; }

    public required string ReopenedSession { get; init; }

    public required string EarlierInRecentFormat { get; init; }

    public required string EarlierKeptFormat { get; init; }

    public required string NotSavedFormat { get; init; }

    public required string EarlierArchivedFormat { get; init; }

    public required string CopySaved { get; init; }

    public required string SaveWhileBusy { get; init; }

    public required string UntitledSession { get; init; }

    public required string StoreOwned { get; init; }

    public string WillRetry( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, WillRetryFormat, reason );

    public string DefaultSessionUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, DefaultSessionUnavailableFormat, reason );

    public string DefaultSessionUnusable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, DefaultSessionUnusableFormat, reason );

    public string Unavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, UnavailableFormat, reason );

    /// <summary>Adds to <paramref name="status"/> where the archived default drawing can be opened.</summary>
    public string EarlierInRecent( string status, string file ) =>
        string.Format( CultureInfo.InvariantCulture, EarlierInRecentFormat, status, file );

    /// <summary>Adds to <paramref name="status"/> that the default drawing could not be archived, and why.</summary>
    public string EarlierKept( string status, string reason ) =>
        string.Format( CultureInfo.InvariantCulture, EarlierKeptFormat, status, reason );

    public string NotSaved( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, NotSavedFormat, reason );

    public string EarlierArchived( string file ) =>
        string.Format( CultureInfo.InvariantCulture, EarlierArchivedFormat, file );

    public static HostRecoveryText English { get; } = new( )
    {
        Ready = "Automatic recovery is ready.",
        ProfileUnavailable = "The Windows profile is unavailable for session files and automatic recovery.",
        Restoring = "Restoring last drawing…",
        WillRetryFormat = "{0} Automatic recovery will retry.",
        WaitingForSettings = "Waiting for readable Windows settings to identify the default session file.",
        DefaultSessionUnavailableFormat = "The default session file is unavailable. Check the location in Settings. {0}",
        DefaultSessionUnusableFormat = "Cannot use the default session file. Check its location and permissions. {0}",
        DefaultSessionOwned = "Another instance owns the default session file. Close it there to continue.",
        UnavailableFormat = "Automatic recovery is unavailable. Save drawing to keep your work. {0}",
        EarlierWillBeArchived = "An earlier unsaved drawing will be archived before saving new recovery work.",
        Recovered = "Recovered unsaved drawing.",
        ReopenedDrawing = "Reopened last drawing. Choose Draw to show it.",
        ReopenedSession = "Reopened saved session. Choose Draw to show it.",
        EarlierInRecentFormat = "{0} The earlier default drawing is available in Recent sessions as {1}.",
        EarlierKeptFormat = "{0} The earlier default drawing remains in recovery. {1}",
        NotSavedFormat = "Recovery could not be saved. Use Save drawing. {0}",
        EarlierArchivedFormat = "Earlier drawing archived as {0}. New recovery copy saved.",
        CopySaved = "Recovery copy saved automatically. Save drawing updates your named file.",
        SaveWhileBusy = "Could not save the session: finish the open file action or dialog first, then try again.",
        UntitledSession = "Untitled",
        StoreOwned = "Another instance already owns the recovery files."
    };

    public static HostRecoveryText SimplifiedChinese { get; } = new( )
    {
        Ready = "自动恢复已就绪。",
        ProfileUnavailable = "Windows 配置文件夹不可用，无法使用会话文件和自动恢复。",
        Restoring = "正在恢复上次的绘图…",
        WillRetryFormat = "{0} 自动恢复将重试。",
        WaitingForSettings = "正在等待可读取的 Windows 设置，以确定默认会话文件。",
        DefaultSessionUnavailableFormat = "默认会话文件不可用。请在设置中检查其位置。{0}",
        DefaultSessionUnusableFormat = "无法使用默认会话文件。请检查其位置和权限。{0}",
        DefaultSessionOwned = "另一个实例正在使用默认会话文件。请先在该实例中关闭它。",
        UnavailableFormat = "自动恢复不可用。请保存绘图以保留您的工作。{0}",
        EarlierWillBeArchived = "保存新的恢复内容之前，将先存档之前的未保存绘图。",
        Recovered = "已恢复未保存的绘图。",
        ReopenedDrawing = "已重新打开上次的绘图。选择“绘制”即可显示。",
        ReopenedSession = "已重新打开保存的会话。选择“绘制”即可显示。",
        EarlierInRecentFormat = "{0} 之前的默认绘图可在最近会话中找到：{1}。",
        EarlierKeptFormat = "{0} 之前的默认绘图仍保留在恢复副本中。{1}",
        NotSavedFormat = "无法保存恢复副本。请使用“保存绘图”。{0}",
        EarlierArchivedFormat = "之前的绘图已存档为 {0}。已保存新的恢复副本。",
        CopySaved = "已自动保存恢复副本。“保存绘图”会更新您命名的文件。",
        SaveWhileBusy = "无法保存会话：请先完成当前的文件操作或对话框，然后重试。",
        UntitledSession = "未命名",
        StoreOwned = "另一个实例正在使用恢复文件。"
    };
}
