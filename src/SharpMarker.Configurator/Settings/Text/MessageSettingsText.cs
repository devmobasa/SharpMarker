using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>One key list and construction for the message settings; languages supply flat tables.</summary>
public abstract class MessageSettingsText
{
    public enum Key
    {
        Notice, NoticeDescription, Toast, ToastDescription, Pause, PauseDescription, Position, PositionDescription, Later, LaterDescription,
        Unit, BottomLeft, BottomRight, TopCenter, UntilRestart, UntilNextOpening, UntilChanged
    }

    protected MessageSettingsText( IReadOnlyDictionary<Key, string> strings, Func<string, string>? transform )
    {
        transform ??= static value => value;
        var words = Enum.GetValues<Key>( ).ToFrozenDictionary( key => key, key => transform( strings[key] ) );
        Captions = new Dictionary<string, string>
        {
            [MessageLimits.NoticeKey] = words[Key.Notice],
            [MessageLimits.ToastKey] = words[Key.Toast],
            [MessageLimits.PauseKey] = words[Key.Pause],
            [MessageLimits.PositionKey] = words[Key.Position],
            [MessageLimits.LaterKey] = words[Key.Later]
        };
        Settings = new Dictionary<string, SettingText>
        {
            [MessageLimits.NoticePath] = new( words[Key.NoticeDescription], words[Key.Unit], words[Key.Notice] ),
            [MessageLimits.ToastPath] = new( words[Key.ToastDescription], words[Key.Unit], words[Key.Toast] ),
            [MessageLimits.PausePath] = new( words[Key.PauseDescription], Label: words[Key.Pause] ),
            [MessageLimits.PositionPath] = new( words[Key.PositionDescription], Label: words[Key.Position] ),
            [MessageLimits.LaterPath] = new( words[Key.LaterDescription], Label: words[Key.Later] )
        };
        Choices = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [MessageLimits.BottomLeft] = words[Key.BottomLeft],
            [MessageLimits.BottomRight] = words[Key.BottomRight],
            [MessageLimits.TopCenter] = words[Key.TopCenter],
            [MessageLimits.UntilRestart] = words[Key.UntilRestart],
            [MessageLimits.UntilNextOpening] = words[Key.UntilNextOpening],
            [MessageLimits.UntilChanged] = words[Key.UntilChanged]
        };
    }

    public IReadOnlyDictionary<string, string> Captions { get; }

    public IReadOnlyDictionary<string, SettingText> Settings { get; }

    public IReadOnlyDictionary<string, string> Choices { get; }
}

public sealed class EnglishMessageSettingsText( Func<string, string>? transform = null ) : MessageSettingsText( Strings, transform )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Notice] = "Info lifetime",
        [Key.NoticeDescription] = $"How long hints and refusals stay in the status line: {MessageLimits.NoticeMinimumMs}–{MessageLimits.NoticeMaximumMs} ms.",
        [Key.Toast] = "Result lifetime",
        [Key.ToastDescription] = $"How long result toasts stay: {MessageLimits.ToastMinimumMs}–{MessageLimits.ToastMaximumMs} ms.",
        [Key.Pause] = "Pause results on hover",
        [Key.PauseDescription] = "Keep a result toast while the pointer is on it. Its remaining time resumes when the pointer leaves.",
        [Key.Position] = "Decision position",
        [Key.PositionDescription] = "Where a message that waits for your choice appears.",
        [Key.Later] = "Later hides decisions",
        [Key.LaterDescription] = "When deferred messages return automatically. Show waiting messages always brings them back.",
        [Key.Unit] = "ms",
        [Key.BottomLeft] = "Bottom left",
        [Key.BottomRight] = "Bottom right",
        [Key.TopCenter] = "Top centre",
        [Key.UntilRestart] = "Until the app restarts",
        [Key.UntilNextOpening] = "Until the next overlay opening",
        [Key.UntilChanged] = "Until the condition changes"
    };
}

public sealed class SimplifiedChineseMessageSettingsText( ) : MessageSettingsText( Strings, null )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Notice] = "信息显示时间",
        [Key.NoticeDescription] = $"提示和拒绝原因在状态栏中的显示时间：{MessageLimits.NoticeMinimumMs}–{MessageLimits.NoticeMaximumMs} 毫秒。",
        [Key.Toast] = "结果显示时间",
        [Key.ToastDescription] = $"结果通知的显示时间：{MessageLimits.ToastMinimumMs}–{MessageLimits.ToastMaximumMs} 毫秒。",
        [Key.Pause] = "悬停时暂停结果通知",
        [Key.PauseDescription] = "指针停留在结果通知上时保留通知，移开后继续剩余的显示时间。",
        [Key.Position] = "待决定消息的位置",
        [Key.PositionDescription] = "等待您选择的消息出现的位置。",
        [Key.Later] = "稍后隐藏到何时",
        [Key.LaterDescription] = "推迟处理的消息何时自动重新出现。“显示待处理消息”可随时重新打开。",
        [Key.Unit] = "毫秒",
        [Key.BottomLeft] = "左下",
        [Key.BottomRight] = "右下",
        [Key.TopCenter] = "顶部居中",
        [Key.UntilRestart] = "直到应用重启",
        [Key.UntilNextOpening] = "直到下次打开叠层",
        [Key.UntilChanged] = "直到条件改变"
    };
}
