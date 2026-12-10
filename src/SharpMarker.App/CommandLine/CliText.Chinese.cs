namespace SharpMarker.App;

internal sealed class SimplifiedChineseCliText( ) : CliText( new Dictionary<CliCaption, string>
{
    [CliCaption.Help] = HelpText,
    [CliCaption.CaptureOptions] = "单独运行 --captures [show latest]。可以加上 --language 和 --json。",
    [CliCaption.NoCaptures] = "没有已保存的截图。",
    [CliCaption.CaptureRow] = "{0}\t{1}\t{2}\t{3}",
    [CliCaption.CaptureDrawings] = "含绘图",
    [CliCaption.CaptureClean] = "无绘图",
    [CliCaption.CaptureSourceUnknown] = "来源未知",
    [CliCaption.StatusOptions] = "单独运行 --status。可以加上 --language 和 --json。",
    [CliCaption.StatusShown] = "显示",
    [CliCaption.StatusHidden] = "隐藏",
    [CliCaption.StatusOverview] = "Wayscriber 正在运行（{0}，{1}）。模式：{2}。录制：{3}。",
    [CliCaption.StatusTool] = "工具：{0}。颜色：{1}。大小：{2}。",
    [CliCaption.StatusCanvas] = "画板：{0}。页面：{1}。",
    [CliCaption.StatusSession] = "会话文件：{0}",
    [CliCaption.StatusProcess] = "进程 ID：{0}。内存：{1} 字节。版本：{2}。",
    [CliCaption.StatusCapabilities] = "冻结：{0}。屏幕复制：{1}。门户：{2}。窗口选择：{3}。",
    [CliCaption.StatusYes] = "是",
    [CliCaption.StatusNo] = "否",
    [CliCaption.RemoteOptions] = "单独运行 --do 或 --daemon-action。可以加上 --origin、--wait、--language 和 --json。",
    [CliCaption.RemoteValue] = "请在命令名后加上一个 value=… 参数。",
    [CliCaption.RemoteOrigin] = "请为 --origin 选择 key、palette、cli 或 agent。",
    [CliCaption.RemoteDone] = "已完成。",
    [CliCaption.RemoteInvalid] = "Wayscriber 无法读取请求。运行 wayscriber --help 查看帮助。",
    [CliCaption.QuestionOptions] = "请用 --ask 提出问题，再选择截图范围和输出选项。",
    [CliCaption.QuestionCrop] = "请在 --region 和 --window 中选择一个。",
    [CliCaption.QuestionTimeout] = "请将 --timeout 设为 {0} 到 {1} 秒之间的整数。",
    [CliCaption.QuestionWaiting] = "正在等待你在 Wayscriber 中回答…",
    [CliCaption.QuestionSaved] = "已保存截图包，共 {0} 个标记。",
    [CliCaption.QuestionCancelled] = "用户取消了屏幕标注。",
    [CliCaption.QuestionTimedOut] = "屏幕标注已超时。",
    [CliCaption.QuestionControlDisabled] = "远程控制已关闭。请在设置中启用“允许脚本和智能体控制 Wayscriber”。",
    [CliCaption.QuestionBusy] = "另一个屏幕标注请求尚未结束。",
    [CliCaption.QuestionSaveFailed] = "Wayscriber 无法保存或读取截图包。",
    [CliCaption.QuestionUnavailable] = "Wayscriber 无法打开标注请求或截取屏幕。",
    [CliCaption.RemoteUnavailable] = "Wayscriber 没有应答。请先确认当前状态，再重试。",
    [CliCaption.HelpNext] = "运行 wayscriber --list-commands 查看所有命令。如有问题，请运行 wayscriber --doctor。",
    [CliCaption.UsageNext] = "运行 wayscriber --help 查看帮助和可用选项。",
    [CliCaption.UnknownOption] = "未知参数“{0}”。",
    [CliCaption.UnknownCommand] = "未知命令“{0}”。运行 wayscriber --list-commands 查看命令名称。",
    [CliCaption.Suggestion] = "您是否要用 {0}？",
    [CliCaption.NoDaemon] = "Wayscriber 未运行。运行 wayscriber --daemon，或用 wayscriber --install-service 设置服务。",
    [CliCaption.StopUnconfirmed] = "运行 wayscriber --doctor 查看实例是否仍在运行。",
    [CliCaption.StopBeforeRetry] = "先运行 wayscriber --stop，再重试。",
    [CliCaption.ActiveOnlyControl] = "此状态配置中已有 Wayscriber 活动实例。\n请关闭该实例的叠层。",
    [CliCaption.StoppingControl] = "运行中的 Wayscriber 实例正在退出。\n请等待实例退出后重试。",
    [CliCaption.ProfileInUse] = "此状态配置中已有 Wayscriber 实例。",
    [CliCaption.ReleaseProfileBeforeRetry] = "如果是活动叠层，请关闭它。如果后台实例占用此配置，请运行 wayscriber --stop。然后重试。",
    [CliCaption.LaunchOverridesRunning] = "启动选项无法更改运行中的实例。",
    [CliCaption.SeeDoctor] = "运行 wayscriber --doctor 查看详情。",
    [CliCaption.CheckConfiguration] = "运行 wayscriber --check-config 查找配置问题。",
    [CliCaption.SetupNext] = "运行 wayscriber --doctor，或打开“设置 › 系统 › 后台”查看设置状态。",
    [CliCaption.SettingsBackground] = "后台模式已禁用。请在“设置 › 系统 › 后台”中启用。",
    [CliCaption.SessionNotFound] = "未更改会话名称。最近会话列表中没有此文件。请在“设置 › 系统 › 会话”中查找其路径。",
    [CliCaption.SessionNext] = "运行 wayscriber --session-info 查看已保存的会话。",
    [CliCaption.UpdateFailed] = "已跳过更新检查：无法读取配置。",
    [CliCaption.JsonRequiresCommand] = "请将 --json 与 --doctor、列表命令或后台控制请求一起使用。",
    [CliCaption.SessionInfoFailed] = "无法读取已保存的会话（{0}）。请打开“设置 › 系统 › 会话”查看。",
    [CliCaption.ConfigPath] = "配置文件：{0}",
    [CliCaption.StatePath] = "状态文件夹：{0}",
    [CliCaption.LogPath] = "日志文件：{0}",
    [CliCaption.SocketPath] = "激活套接字：{0}",
    [CliCaption.DaemonPid] = "后台进程 ID：{0}",
    [CliCaption.PidUnavailable] = "不可用",
    [CliCaption.PidStopped] = "未运行",
    [CliCaption.NoLog] = "找不到日志文件 {0}。要写入日志，请运行 wayscriber --active --log-file PATH。",
    [CliCaption.InvalidLogLines] = "--lines 需要大于或等于 0 的整数。",
    [CliCaption.LogOptions] = "请将 --logs 与 --lines、--follow、--log-file 或 --language 一起使用。其他操作请单独运行。",
    [CliCaption.ConfigCheckOptions] = "请将 --check-config 与 --config 或 --language 一起使用。其他操作请单独运行。",
    [CliCaption.CompletionOptions] = "请单独运行 --completions。",
    [CliCaption.InvalidShell] = "请为 --completions 选择 bash、zsh 或 fish。",
    [CliCaption.ConfigExists] = "文件存在：是",
    [CliCaption.ConfigMissing] = "文件存在：否",
    [CliCaption.ConfigSource] = "使用的配置：{0}",
    [CliCaption.ConfigDefaults] = "内置默认配置",
    [CliCaption.ConfigIssue] = "{0} [{1}]：{2}。生效值：{3}",
    [CliCaption.ConfigSourceAbove] = "见上方的配置来源",
    [CliCaption.ConfigNoValue] = "已忽略",
    [CliCaption.ConfigNext] = "请在“设置”中更正这些值，或编辑配置文件后重新运行 wayscriber --check-config。",
    [CliCaption.ConfigBinding] = "keybindings.{0}：{1}。生效的快捷键：{2}",
    [CliCaption.ConfigUnknownCommand] = "未知命令",
    [CliCaption.ConfigCollision] = "{0} 保留 {1}",
    [CliCaption.ConfigInvalidBinding] = "无效快捷键“{0}”",
    [CliCaption.ConfigNoBinding] = "无",
    [CliCaption.ConfigFontKept] = "保留配置中的字体。请安装该字体，或在“设置”中选择其他字体。",
    [CliCaption.KeymapOptions] = "请将 --print-keymap 与 --config、--json 或 --language 一起使用。其他操作请单独运行。",
    [CliCaption.KeymapReadFailed] = "无法读取配置文件 {0}（{1}）。",
    [CliCaption.KeymapRow] = "  {0}  {1}（{2}）",
    [CliCaption.KeymapDefault] = "内置默认",
    [CliCaption.KeymapConfigured] = "来自配置文件",
    [CliCaption.KeymapConflicts] = "    与{0}冲突",
    [CliCaption.KeymapProblems] = "快捷键问题",
    [CliCaption.KeymapTextEditing] = "{0}（编辑画布文字时）",
    [CliCaption.KeymapShapeDrag] = "{0}（拖动形状时）",
    [CliCaption.KeymapOutsideShapeDrag] = "{0}（未拖动形状时）",
    [CliCaption.KeymapSelectTool] = "{0}（使用选择工具时）",
    [CliCaption.KeymapSelection] = "{0}（需要先选中对象）",
    [CliCaption.KeymapCanvas] = "{0}（由画布处理）",
    [CliCaption.KeymapCanvasConflict] = "画布会处理 {1}，因此无法将它用于“{0}”。",
    [CliCaption.KeymapCheckSelectedConfiguration] = "运行 wayscriber --check-config，并传入相同的 --config 参数。"
} )
{
    private const string HelpText = """
        Wayscriber - Wayland 屏幕标注覆盖层

        退出代码
          0  已完成或无需更改
          1  操作被拒绝或失败
          2  用法错误
          3  Wayscriber 未运行或找不到目标
          75 已有实例在运行

        运行
          -a, --active          立即打开覆盖层
          -d, --daemon          在后台运行
          -m, --mode BOARD      按标识选择画板（overlay、whiteboard（白板）、blackboard（黑板）或模板标识）
          -c, --config PATH     读取指定的配置文件
              --log-file PATH   将日志写入指定文件
          -v, --verbose         写入调试消息
              --toggle          显示或隐藏后台实例的覆盖层
              --daemon-toggle   --toggle 的旧名称
              --frozen          与 --toggle 一起使用，显示冻结的桌面
              --freeze          启动覆盖层并冻结桌面
              --freeze-on-show  与 --daemon 一起使用，每次显示时冻结桌面
              --no-tray         与 --daemon 一起使用，隐藏托盘图标
              --stop            保存并停止后台实例
              --signal          请求后台实例切换显示
              --language auto|en|zh-CN  选择本次运行使用的界面语言
              --list-languages  列出界面语言的代码和名称

        绘图
              --passthrough     切换输入是否传给桌面
              --draw-on         在透传时绘图，直到收到 --draw-off
              --draw-off        结束 --draw-on
              --draw-toggle     在透传时切换绘图
              --draw-stroke     绘制一次，然后恢复透传
              --do ID [value=…] 执行命令并报告结果
              --ask 问题 [--now] [--region|--window] [--json] [--timeout 秒数]
                              请用户标注屏幕，并等待截图包
                              JSON 会列出带编号的标记、备注和未编号的标记
              --now             与 --ask 一起使用，立即截图
              --daemon-action NAME  --do 的别名
              --origin key|palette|cli|agent  指明 --do 的来源
              --wait            等待 --do 启动的操作完成
              --list-commands   列出可用的命令名称
              --light-toggle、--light-draw-on、--light-draw-off、--light-draw-toggle  旧版选项

        会话
              --session PATH    选择会话文件
              --session-file PATH  选择会话文件并启用保存和恢复
              --session-info    查看已保存的会话
              --clear-session   清除已保存的会话并保留恢复副本
              --clear-tool-state  重置已保存的工具默认值
              --rename-session NAME  重命名用 --session 选中的最近会话
              --resume-session、--no-resume-session  设置本次启动是否保存和恢复会话
              --exit-after-capture、--no-exit-after-capture  设置捕获后是否关闭覆盖层

        设置
              --install-service 安装、启用并启动 systemd 用户服务
              --no-enable       与 --install-service 一起使用，只写入服务文件
              --remove-service  停止服务并恢复之前的设置
              --install-desktop-entry、--remove-desktop-entry  设置或恢复桌面条目
              --service-status  查看服务和桌面条目的状态
              --print-binds hyprland-lua|hyprland-conf  输出 Hyprland 快捷键配置
              --portal、--cli   选择 --print-binds 输出的快捷键类型
              --import-wayscriber [--dry-run]  导入 Wayscriber 0.9 的设置和会话
              --check-update    检查是否有新版本，无需下载

        诊断
              --captures [show latest] [--json]  查看最近保存的截图，无需启动 Wayscriber
              --status [--json]  查看运行中的实例及其功能
              --about           输出配置路径并打开“关于”窗口
              --print-config    以 JSON 输出生效的配置
              --check-config    查找配置和快捷键问题
              --print-keymap [--json]  列出实际生效的覆盖层快捷键和冲突，无需启动 Wayscriber
              --logs [-n N] [--follow]  输出最新日志（默认 50 行）
              --completions bash|zsh|fish  输出 shell 自动完成脚本
              --doctor          报告桌面、截图和设置状态。始终返回 0。
              --json            以 JSON 输出诊断、列表或后台控制回复
          -V, --version         输出版本
          -h, --help            输出此帮助

        带值的选项也接受 --option=VALUE。路径可以用 ~/ 开头。使用 -- 结束选项。

        示例
          wayscriber --active --mode whiteboard
          wayscriber --do palette.palette-colour value=#ff0000
          wayscriber --session-info --session ~/talk.wayscriber
          wayscriber --print-keymap --config ~/custom.json --json
          wayscriber --doctor --json
        """;
}
