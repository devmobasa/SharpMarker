using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public abstract class DecisionText
{
    public enum Key
    {
        Recover, Discard, Delete, Keep, Later, OpenSessions, DismissAll, Waiting, Position, SingleRecording, MultipleRecordings,
        DeleteRecording, DeleteRecordings, Deleted, Fallback, Megabytes, Minutes, UnknownRecording, FallbackUnbound,
        UnknownRecordingFacts, UnknownRecordingsFacts, DeleteUnknownRecording, DeleteUnknownRecordings, ReviewCopies, RecoveryCopies,
        ConfigurationIssues, NamedProblem, StorageWarning, MissingImages, Retry, MissingFont,
        BackupOpenedUnreadable, BackupOpenedMissing, KeptAs, UndoLost, SessionUnopened
    }

    private const double BytesPerMegabyte = 1000000;

    private const string DateFormat = "yyyy-MM-dd HH:mm";

    private readonly FrozenDictionary<Key, string> _strings;

    protected DecisionText( IReadOnlyDictionary<Key, string> strings, Func<string, string>? transform )
    {
        _strings = TextTables.Translate( strings, transform );
        foreach ( var key in Enum.GetValues<Key>( ) )
        {
            _ = _strings[key];
        }
    }

    public IReadOnlyDictionary<Key, string> Words => _strings;

    public string Recover => Words[Key.Recover];

    public string Discard => Words[Key.Discard];

    public string Delete => Words[Key.Delete];

    public string Keep => Words[Key.Keep];

    public string Later => Words[Key.Later];

    public string OpenSessions => Words[Key.OpenSessions];

    public string DismissAll => Words[Key.DismissAll];

    public string Deleted => Words[Key.Deleted];

    public string ReviewCopies => Words[Key.ReviewCopies];

    public string Retry => Words[Key.Retry];

    public string MissingFont => Words[Key.MissingFont];

    public string ConfigurationIssues( string file, int count, string first, string error ) => Format( Key.ConfigurationIssues, file, count, first, error );

    public string NamedProblem( string file, string problem ) => Format( Key.NamedProblem, file, problem );

    public string StorageWarning( long sizeMiB, long thresholdMiB ) => Format( Key.StorageWarning, sizeMiB, thresholdMiB );

    public string MissingImages( int count ) => Format( Key.MissingImages, count );

    /// <summary>That a session opened from its backup, when that was saved, and whether the newer file was missing or could not be read.</summary>
    public string BackupOpened( DateTimeOffset savedAt, bool missing )
    {
        var date = savedAt.ToLocalTime( ).ToString( DateFormat, CultureInfo.InvariantCulture );

        return Format( missing ? Key.BackupOpenedMissing : Key.BackupOpenedUnreadable, date );
    }

    public string KeptAs( string file ) => Format( Key.KeptAs, file );

    public string UndoLost => Words[Key.UndoLost];

    /// <summary>That a session file did not open at launch and why, and that a new session took its place.</summary>
    public string SessionUnopened( string reason ) => Format( Key.SessionUnopened, reason );

    public string Waiting( int count ) => Format( Key.Waiting, count );

    public string Position( int position, int count ) => Format( Key.Position, position, count );

    public string Recoveries( int count ) => Format( Key.RecoveryCopies, count );

    public string Fallback( string? binding ) => binding is null ? Words[Key.FallbackUnbound] : Format( Key.Fallback, binding );

    public string Recording( RecordingFacts facts )
    {
        if ( facts.Started is null && facts.Bytes == 0 && facts.Duration == TimeSpan.Zero )
        {
            return Words[Key.UnknownRecording];
        }

        var size = Format( Key.Megabytes, facts.Bytes / BytesPerMegabyte );
        if ( facts.Started is null )
        {
            return facts.Count == 1 ? Format( Key.UnknownRecordingFacts, size ) : Format( Key.UnknownRecordingsFacts, facts.Count, size );
        }

        var minutes = Format( Key.Minutes, Math.Max( 0, ( int ) Math.Ceiling( facts.Duration.TotalMinutes ) ) );
        if ( facts.Count == 1 )
        {
            var date = facts.Started.Value.ToLocalTime( ).ToString( DateFormat, CultureInfo.InvariantCulture );

            return Format( Key.SingleRecording, date, minutes, size );
        }

        return Format( Key.MultipleRecordings, facts.Count, minutes, size );
    }

    public string ConfirmRecording( RecordingFacts facts )
    {
        if ( facts.Started is null )
        {
            return facts.Count == 1 ? Words[Key.DeleteUnknownRecording] : Format( Key.DeleteUnknownRecordings, facts.Count );
        }

        var minutes = Math.Max( 0, ( int ) Math.Ceiling( facts.Duration.TotalMinutes ) );

        return facts.Count == 1 ? Format( Key.DeleteRecording, minutes ) : Format( Key.DeleteRecordings, facts.Count, minutes );
    }

    private string Format( Key key, params object[] values ) => string.Format( CultureInfo.InvariantCulture, Words[key], values );
}

public sealed class EnglishDecisionText( Func<string, string>? transform = null ) : DecisionText( Strings, transform )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Recover] = "Recover",
        [Key.Discard] = "Discard",
        [Key.Delete] = "Delete",
        [Key.Keep] = "Keep",
        [Key.Later] = "Later",
        [Key.OpenSessions] = "Open sessions",
        [Key.DismissAll] = "Dismiss all",
        [Key.Waiting] = "{0} waiting",
        [Key.Position] = "{0} of {1}",
        [Key.SingleRecording] = "Unfinished screen recording · {0} · {1} · {2}",
        [Key.MultipleRecordings] = "{0} unfinished recordings · {1} · {2}",
        [Key.DeleteRecording] = "Delete the {0}-minute recording?",
        [Key.DeleteRecordings] = "Delete {0} recordings ({1} minutes)?",
        [Key.Deleted] = "Recording deleted",
        [Key.Fallback] = "Unfinished recording: press {0} for Recover recording or Discard recording",
        [Key.Megabytes] = "{0:0.#} MB",
        [Key.Minutes] = "{0} min",
        [Key.UnknownRecording] = "Unfinished screen recording",
        [Key.FallbackUnbound] = "Unfinished recording: open the command palette for Recover recording or Discard recording",
        [Key.UnknownRecordingFacts] = "Unfinished screen recording · {0}",
        [Key.UnknownRecordingsFacts] = "{0} unfinished recordings · {1}",
        [Key.DeleteUnknownRecording] = "Delete the unfinished recording?",
        [Key.DeleteUnknownRecordings] = "Delete {0} unfinished recordings?",
        [Key.ReviewCopies] = "Review copies",
        [Key.RecoveryCopies] = "{0} recovery copies found",
        [Key.ConfigurationIssues] = "{0} · invalid values: {1} · first: {2}: {3}",
        [Key.NamedProblem] = "{0} · {1}",
        [Key.StorageWarning] = "Session images use {0} MiB · warning at {1} MiB",
        [Key.MissingImages] = "{0} session images missing · Restore their image files, then Retry",
        [Key.Retry] = "Retry",
        [Key.MissingFont] = "CJK font missing · Install Noto Sans CJK and restart Wayscriber. " +
                            "See --doctor for details, or change interface language in Settings.",
        [Key.BackupOpenedUnreadable] = "Opened the backup saved {0} · The newer file could not be read",
        [Key.BackupOpenedMissing] = "Opened the backup saved {0} · The newer file was missing",
        [Key.KeptAs] = "Kept as {0}",
        [Key.UndoLost] = "Some undo steps could not be restored",
        [Key.SessionUnopened] = "Not opened: {0} · The file is unchanged and a new session was started"
    };
}

public sealed class SimplifiedChineseDecisionText( ) : DecisionText( Strings, null )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Recover] = "恢复",
        [Key.Discard] = "放弃",
        [Key.Delete] = "删除",
        [Key.Keep] = "保留",
        [Key.Later] = "稍后",
        [Key.OpenSessions] = "打开会话",
        [Key.DismissAll] = "全部忽略",
        [Key.Waiting] = "{0} 条待处理",
        [Key.Position] = "{0}/{1}",
        [Key.SingleRecording] = "未完成的屏幕录制 · {0} · {1} · {2}",
        [Key.MultipleRecordings] = "{0} 个未完成的录制 · {1} · {2}",
        [Key.DeleteRecording] = "删除这段 {0} 分钟的录制？",
        [Key.DeleteRecordings] = "删除 {0} 段录制（共 {1} 分钟）？",
        [Key.Deleted] = "录制已删除",
        [Key.Fallback] = "发现未完成的录制：按 {0}，选择恢复录制或丢弃录制",
        [Key.Megabytes] = "{0:0.#} MB",
        [Key.Minutes] = "{0} 分钟",
        [Key.UnknownRecording] = "未完成的屏幕录制",
        [Key.FallbackUnbound] = "发现未完成的录制：打开命令面板，选择恢复录制或丢弃录制",
        [Key.UnknownRecordingFacts] = "未完成的屏幕录制 · {0}",
        [Key.UnknownRecordingsFacts] = "{0} 个未完成的录制 · {1}",
        [Key.DeleteUnknownRecording] = "删除未完成的录制？",
        [Key.DeleteUnknownRecordings] = "删除 {0} 个未完成的录制？",
        [Key.ReviewCopies] = "查看副本",
        [Key.RecoveryCopies] = "找到 {0} 份恢复副本",
        [Key.ConfigurationIssues] = "{0} · {1} 个无效值 · 首项：{2}：{3}",
        [Key.NamedProblem] = "{0} · {1}",
        [Key.StorageWarning] = "会话图像占用 {0} MiB · 警告阈值为 {1} MiB",
        [Key.MissingImages] = "缺少 {0} 个会话图像 · 恢复图像文件后重试",
        [Key.Retry] = "重试",
        [Key.MissingFont] = "CJK font missing · Install Noto Sans CJK and restart Wayscriber. 用 --doctor 查看详情，或在设置中更改界面语言。",
        [Key.BackupOpenedUnreadable] = "已打开 {0} 保存的备份 · 无法读取较新的文件",
        [Key.BackupOpenedMissing] = "已打开 {0} 保存的备份 · 较新的文件缺失",
        [Key.KeptAs] = "已保留为 {0}",
        [Key.UndoLost] = "部分撤销步骤无法恢复",
        [Key.SessionUnopened] = "无法打开：{0} · 文件保持不变，已新建会话"
    };
}
