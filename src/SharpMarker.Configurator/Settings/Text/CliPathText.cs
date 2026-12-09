using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

public abstract class CliPathText
{
    public enum Key
    {
        Add, Help, Missing, MacAdd, MacHelp, MacMissing, Binary, NoVersion, Present, Collision, Unavailable, Failed, ShellPath, AddedOnWindows,
        NeedsApplications, DestinationOccupied
    }

    protected CliPathText( IReadOnlyDictionary<Key, string> strings, Func<string, string>? transform )
    {
        transform ??= static value => value;
        Words = Enum.GetValues<Key>( )
            .ToFrozenDictionary( key => key, key => transform( strings[key] ) );
    }

    internal IReadOnlyDictionary<Key, string> Words { get; }

    public string Add => Words[Key.Add];

    public string Help => Words[Key.Help];

    public string Missing => Words[Key.Missing];

    public string MacAdd => Words[Key.MacAdd];

    public string MacHelp => Words[Key.MacHelp];

    public string MacMissing => Words[Key.MacMissing];

    public string Failed => Words[Key.Failed];

    public string Binary( string path, string? version ) =>
        string.Format( CultureInfo.InvariantCulture, Words[Key.Binary], path, version ?? Words[Key.NoVersion] );

    public string Feedback( CliPathOutcome outcome, string? path ) => outcome switch
    {
        CliPathOutcome.NeedsShellPath => Format( Key.ShellPath, path ),
        CliPathOutcome.AddedOnWindows => Format( Key.AddedOnWindows, path ),
        CliPathOutcome.Present => Format( Key.Present, path ),
        CliPathOutcome.Collision => Format( Key.Collision, path ),
        CliPathOutcome.DestinationOccupied => Format( Key.DestinationOccupied, path ),
        CliPathOutcome.Unavailable => Words[Key.Unavailable],
        CliPathOutcome.NeedsApplications => Words[Key.NeedsApplications],
        _ => Failed
    };

    private string Format( Key key, string? path ) => string.Format( CultureInfo.InvariantCulture, Words[key], path );
}

internal sealed class EnglishCliPathText( Func<string, string>? transform = null ) : CliPathText( Strings, transform )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Add] = "Add wayscriber to PATH",
        [Key.Help] = "This checks the registered Windows PATH. If you customize your shell, run Get-Command wayscriber in PowerShell before adding.",
        [Key.Missing] = "No wayscriber command found on the registered Windows PATH.",
        [Key.MacAdd] = "Create wayscriber command link",
        [Key.MacHelp] = "This checks the Settings PATH. Your shell can use a different PATH.",
        [Key.MacMissing] = "No wayscriber command found on the Settings PATH.",
        [Key.Binary] = "{0} · Version {1}",
        [Key.NoVersion] = "unavailable",
        [Key.Present] = "{0} already points to this copy of Wayscriber.",
        [Key.Collision] = "Kept the existing command at {0}. Remove it from PATH before adding this copy.",
        [Key.Unavailable] = "Open Settings from an installed copy of Wayscriber to add the command.",
        [Key.Failed] = "Could not add wayscriber to PATH. Check the folder permissions and try again.",
        [Key.ShellPath] = "The link is at {0}. In your shell, append its folder to PATH, then open a new terminal.",
        [Key.AddedOnWindows] = "Added the folder for {0} to PATH. Sign out of Windows and back in, then run wayscriber --version.",
        [Key.NeedsApplications] = "Move Wayscriber to Applications. Reopen Settings from that copy to create the command link.",
        [Key.DestinationOccupied] = "An entry already exists at {0}. See the macOS command link steps in the install guide " +
                                    "to check it with readlink and remove a stale link."
    };
}

internal sealed class SimplifiedChineseCliPathText( ) : CliPathText( Strings, null )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Add] = "将 wayscriber 添加到 PATH",
        [Key.Help] = "这里检查 Windows 中已注册的 PATH。如果你自定义了 Shell，请先在 PowerShell 中运行 Get-Command wayscriber，再添加命令。",
        [Key.Missing] = "在 Windows 中已注册的 PATH 上找不到 wayscriber 命令。",
        [Key.MacAdd] = "创建 wayscriber 命令链接",
        [Key.MacHelp] = "这里检查设置应用的 PATH。你的 Shell 可以使用不同的 PATH。",
        [Key.MacMissing] = "在设置应用的 PATH 中找不到 wayscriber 命令。",
        [Key.Binary] = "{0} · 版本 {1}",
        [Key.NoVersion] = "无法读取",
        [Key.Present] = "{0} 已指向此 Wayscriber。",
        [Key.Collision] = "已保留 {0} 中的现有命令。请先将其从 PATH 中移除，再添加此版本。",
        [Key.Unavailable] = "请从已安装的 Wayscriber 打开设置，再添加命令。",
        [Key.Failed] = "无法将 wayscriber 添加到 PATH。请检查文件夹权限后重试。",
        [Key.ShellPath] = "链接位于 {0}。请在 Shell 中将该文件夹加到 PATH 的末尾，然后打开新终端。",
        [Key.AddedOnWindows] = "已将 {0} 所在的文件夹添加到 PATH。请退出 Windows 登录后重新登录，再运行 wayscriber --version。",
        [Key.NeedsApplications] = "请将 Wayscriber 移到“应用程序”，再从那里重新打开设置以创建命令链接。",
        [Key.DestinationOccupied] = "{0} 已有内容。请参阅安装文档中的 macOS 命令链接步骤，用 readlink 检查链接，再移除失效的链接。"
    };
}
