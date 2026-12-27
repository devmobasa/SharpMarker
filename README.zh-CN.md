# wayscriber

[![许可证](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11%20Native%20AOT-512BD4.svg)](https://dotnet.microsoft.com/)

[English](README.md) · **简体中文**

> 本页是英文 README 的机器辅助翻译。如中英文内容不一致，以[英文版](README.md)为准。欢迎中文读者审阅并纠正翻译。

一款类似 ZoomIt 的 Linux/Wayland 实时屏幕标注工具，用 C# 编写，以 .NET Native AOT 构建。

在任意应用上绘图，演示时可放大或冻结屏幕，并在会话之间保留画板。在 Linux 上，后台服务只需一个快捷键即可显示或隐藏叠层。

[安装](#安装) · [快速上手](#首次启动) · [操作参考](#操作参考) · [配置](#配置) · [故障排查](#故障排查) · [完整文档](docs/README.md)

![向工具栏绘图时，工具栏会让开；笔画结束后，它会回到原位](docs/demos/showcase/controls-dodge.gif)

*向控件绘图时，控件会让开，为笔迹留出空间。*

## 平台支持

| 平台 | 状态 | 说明 |
|----------|--------|-------|
| Wayland (layer-shell) | ✅ 支持 | Hyprland、Sway、KDE Plasma (KWin) 以及其他支持 `wlr-layer-shell` 的合成器 |
| GNOME | ⚠️ 部分支持 | 叠层以最大化窗口打开；不支持[轻量穿透](docs/features.md#passthrough)（英文）、跨显示器绘图和移动到其他显示器 |
| X11 | ❌ | 不支持 |
| Windows 11 (x64) | 预览版 | 每次只能在一个显示器上绘图；尚不支持录屏和选取窗口。[Windows 版 Wayscriber](#windows-版-wayscriber) |
| macOS 26+（Apple 芯片） | 预览版 | 每次只能在一个显示器上绘图。[macOS 版 Wayscriber](#macos-版-wayscriber) |

从 1.0 起，每个 GitHub 发布版都在 Linux 软件包旁提供 Windows 和 macOS 下载。

冻结、区域预览和包含绘图的截图需要通过 `ext-image-copy-capture` 或 `wlr-screencopy` 直接捕获屏幕。如果合成器两者都不提供，截图、缩放、文字识别和屏幕取色器会使用桌面的截图门户（可能会请求您授权），冻结则不可用。在 Hyprland 和 Sway 上，区域选择器和测量可以选取窗口。

`wayscriber --doctor` 会检查您的系统：列出每个 Wayland 协议、门户和工具是否存在，以及哪些功能需要它们。

Linux 版 1.0 发布包为 x86-64 构建，需要 glibc 2.38 或更新版本。请参阅 [Debian 和 Ubuntu](#debian-和-ubuntu) 以及 [Fedora 和 RHEL](#fedora-和-rhel) 中的说明。AUR 软件包和 Nix 不受影响。[源码构建](#从源码构建)也可在 ARM64 上构建。

## 功能

### 绘图

拖动即可用画笔绘图。按住 <kbd>Shift</kbd> 画直线，按住 <kbd>Ctrl</kbd> 画矩形，按住 <kbd>Tab</kbd> 画椭圆，按住 <kbd>Ctrl+Shift</kbd> 画箭头。

![黑色笔画在深色窗口上出现对比边缘，且仅在需要的位置显示](docs/demos/showcase/stroke-halo.gif)

*笔迹光晕让笔画在浅色和深色背景上都清晰可读。*

- 手绘画笔（<kbd>F</kbd>）、荧光笔（<kbd>H</kbd>）和橡皮擦（<kbd>D</kbd>）；橡皮擦擦除整个对象，按 <kbd>Ctrl+Shift+E</kbd> 后则擦除圆形或方形笔刷下的笔迹
- 形状笔（<kbd>S</kbd>）：明确的直线、圆、椭圆、矩形或三角形会变成规整、可编辑的形状；其他笔画保留手绘效果，撤销一次即可将识别出的形状恢复为原始笔迹
- 在样式栏的 **笔感** 面板中设置画笔平滑和形状识别
- 形状：直线、矩形、椭圆、三角形、平行四边形、菱形、正多边形和自由多边形，支持填充开关
- 三种样式的箭头（标准、尖头和弯曲），箭头端点可位于终点、起点或两端，可选自动编号标签，端点可附着在形状上；用于分步讲解的编号步骤标记（<kbd>C</kbd>）
- 四种样式的遮盖：模糊、像素化、安全遮盖（默认）和涂黑
- 多行文本（<kbd>T</kbd>）和便签（<kbd>N</kbd>），支持粗体、斜体、文本光晕、列表和复选清单，以及从右向左书写和混合书写的文字
- 印章（勾选、叉号、问号、感叹号、星形、爱心、点赞和旗帜）和图像（<kbd>Ctrl+Alt+I</kbd>，或用 <kbd>Ctrl+V</kbd> 粘贴）
- 颜色选择器、带像素放大镜的屏幕取色器（<kbd>I</kbd>）、调色板，以及通过快捷键或滚轮调整大小
- 可浏览所有已安装字体族的字体选择器，以及使用 <kbd>Shift+T</kbd> 循环切换的可配置字体列表
- 预设：五个槽位，每个槽位保存一种工具及其颜色、大小和样式；应用：<kbd>1</kbd>–<kbd>5</kbd>，保存：<kbd>Shift+1</kbd>–<kbd>Shift+5</kbd>，清除：<kbd>Ctrl+1</kbd>–<kbd>Ctrl+5</kbd>；另有命名样式预设
- 智能参考线、对齐与分布，以及拖动形状时显示的尺寸标记
- 颜色配置（打印、高对比度以及您自己的配置），用于打印、投影仪和浅色主题预览

![字体选择器列出已安装的字体，并用各自的字体显示名称](docs/demos/showcase/font-picker.gif)

*搜索字体，查看各自的字形，并应用到所选文字。*

[![在文本框和便签中输入列表和复选清单标记，然后将其复制为 Markdown](docs/demos/showcase/markdown-lists.gif)](docs/demos/showcase/markdown-lists.mp4)

*便签的文本可以编辑：按 <kbd>N</kbd>，点击后输入。以 `- ` 或 `[ ] ` 开始一行即可创建列表或复选清单。点击图片打开视频。*

[![在同一个文本框中输入希伯来文、阿拉伯文、英文和数字，每行采用各自的书写方向](docs/demos/showcase/rtl-text.gif)](docs/demos/showcase/rtl-text.mp4)

*希伯来文、阿拉伯文、英文和数字共用一个文本框；每个段落根据其第一个字母确定方向。点击图片打开视频。*

形状笔、画笔平滑、弯曲箭头和附着箭头、光晕、字体、径向菜单、印章和智能参考线的详细说明见[绘图](docs/features.md#drawing)（英文）。

### 选择与编辑

按住 <kbd>Alt</kbd> 点击或按 <kbd>V</kbd> 进行选择。双击形状可打开其属性。

- 双击文本或便签可编辑它，双击图像可裁剪它；<kbd>Ctrl+Alt+P</kbd>、<kbd>Shift+F10</kbd> 或 <kbd>Menu</kbd> 也可打开选区的属性
- 修改颜色、粗细、不透明度、填充、文本样式和箭头端点；锁定、组合、调整层级、创建副本或删除选区
- 复制、剪切和粘贴形状（<kbd>Ctrl+C</kbd>、<kbd>Ctrl+X</kbd>、<kbd>Ctrl+V</kbd>），创建副本（<kbd>Ctrl+D</kbd>），删除（<kbd>Delete</kbd>），撤销／重做
- 对齐与分布，用 <kbd>Tab</kbd> 选择下一个对象，用 <kbd>Ctrl+R</kbd> 重复上次对象操作
- **全部撤销** 和 **全部重做** 一次性更改整个页面；**回放绘图** 逐步回放绘图过程，不会更改任何内容

属性面板各部分的说明见[属性面板](docs/features.md#properties-panel)（英文）。

### 演示工具

按 <kbd>L</kbd> 使用激光指示，按 <kbd>Ctrl+Shift+F</kbd> 冻结屏幕，或用 <kbd>Ctrl</kbd> 加滚轮缩放。

- 激光指示：发光笔迹跟随指针，释放后短暂停留，随后逐渐消失。激光笔迹不会被保存、撤销、选择、导出或捕获
- 在指针处缩放，放大后仍可继续绘图
- 屏幕冻结：暂停显示内容，但应用继续运行
- 聚光灯（<kbd>Shift+F</kbd>）：使跟随指针的开口周围全部变暗，可选 1×–4× 放大倍数
- 编号步骤标记（<kbd>C</kbd>）和自动编号的箭头标签；使用 <kbd>Ctrl+Shift+R</kbd> 重新开始箭头编号
- 点击高亮（<kbd>Ctrl+Shift+H</kbd>），可配置颜色、半径和持续时间；以及在每次点击处显示圆环的高亮指针（<kbd>Ctrl+Alt+H</kbd>）
- 演示模式（<kbd>Ctrl+Shift+M</kbd>）：隐藏界面并强制启用点击高亮。专注模式只隐藏界面，不做其他改变
- 演示计时器：显示在屏幕角落的倒计时
- 输入提示（<kbd>Ctrl+Shift+K</kbd>）：在屏幕上用标签片显示按键和点击，适合演示和录屏
- 测量（<kbd>M</kbd>）：用于区域和窗口的标尺，不捕获任何内容
- 轻量穿透（layer-shell）：笔迹保留在屏幕上，输入可传给下方的应用。在桌面门户中绑定 `wayscriber:draw-toggle`，轻按可开启或关闭绘制，按住可绘制，松开即恢复穿透。运行 `wayscriber --print-binds hyprland-lua --language zh-CN` 查看 Hyprland 示例。参阅[按住绘制](docs/features.md#hold-to-draw)（英文）
  如果松开快捷键后仍在绘制，按 Escape 或点击浮条上的**穿透**即可停止。停止后请再次按下绘制快捷键。
  如果按住绘制因会话锁定而停止，请在解锁后再按绘制快捷键。
  如果 Hyprland 的 Super+Alt+H 绑定没有收到松开操作，下一次按组合键只会重置绑定。再按一次即可绘制。重新加载 Hyprland 配置也可以重置绑定。
  如果按键关闭绘制后系统漏报松开操作，请松开按键，等待一秒后再按。每次重复的按键事件都会重新计时。
  轻按后，叠层必须在按下起一秒内获得键盘焦点，才能保持绘制。即使按住修饰键，Lua 的 Scroll Lock 和 Super+Alt+H 示例在锁屏时也只处理松开操作。请用新示例替换旧绑定，再重新加载 Hyprland 配置。传统配置示例（`hyprland-conf`）仅支持按住绘制。
  使用传统配置时，如果在锁屏时松开，Wayscriber 收不到松开操作。解锁后如果仍在绘制，请按 Escape 停止。
  如果叠层尚未打开，`--draw-toggle` 会取消 `wayscriber:draw-toggle` 尚未生效的绘制请求。
  `--draw-off` 不会结束 `wayscriber:draw-toggle` 当前的按住绘制。
  按下绘制快捷键开始绘制时，会先关闭绘图回放。
  如果在屏幕标注画布中按下绘制快捷键，关闭画布后请松开快捷键，再按一次。

缩放、冻结、聚光灯、激光指示、演示模式、计时器和输入提示的详细说明见[演示](docs/features.md#presenting)（英文）。

### 屏幕标注请求

在 Linux 上运行 `wayscriber --ask "请圈出有问题的按钮" --language zh-CN`。提示条会显示问题和剩余时间。
叠层隐藏时，提示条需要合成器支持 layer-shell。
切换到要标注的应用或工作区，然后点击**开始标注**、按平时显示叠层的快捷键（`wayscriber --toggle`），或在托盘中选择**回答屏幕标注请求…**。
Wayscriber 此时才截图并打开临时画布。若正在绘制、编辑或按住绘制快捷键，请先结束当前操作，再试一次。
点击**开始标注**会截取提示条所在的屏幕。快捷键和托盘会在能识别指针位置时选择指针下的屏幕。
在提示条上点击**取消**可结束等待。进入画布后，按 Enter 提交，按 Escape 取消。

画布默认按绘制顺序为可见标注编号，保存的图像使用相同编号。
箭头和直线的编号靠近起点，手绘笔画的编号靠近笔画上最接近左上角的位置。
将指针移到编号上即可看到提示。单击或右击编号可打开菜单，然后选择**添加备注…**。
绘制或选中标记后，也可按屏幕标注卡片上显示的快捷键添加备注。默认快捷键为 **N**。
也可在命令面板中选择**添加或编辑标记备注…**。
按 Enter 保存备注，按 Escape 取消编辑。清空备注后按 Enter 可删除备注。
备注最多 120 个字符。备注可以撤销和重做，并会写入 `marks.json`、`summary.md` 和命令的 JSON 回复。
单击编号可选择**设为 1 号**，也可在**编号**子菜单中选择位置。其他标记会依次移动，新标记排在末尾。
选中标记后，也可通过命令面板中的**设置标记编号…**或**将此标记设为 1 号**调整顺序。排序支持撤销和重做。
`marks.json`、`summary.md` 和 JSON 回复都按编号顺序列出标记。
若想保留笔画而不显示编号，请单击编号并选择**移除编号**，或选中标记后在命令面板中选择**移除标记编号**。
要恢复编号，请选中标记并在命令面板中选择**为此标记编号**。恢复后，标记排在末尾。
未编号的标记仍会出现在保存的图像中，列在 JSON 的 `unnumbered` 数组和 `summary.md` 的**未编号**部分。
如需隐藏画布上的编号，请在**设置 › 系统 › 守护进程**中关闭**显示屏幕标注编号**。
保存的图像会显示已分配的编号。备注只在实时画布上显示。
隐藏编号时，选中标记后可按卡片上显示的快捷键添加备注。也可以通过命令面板编辑选中标记的备注或编号。

如果脚本已经准备好要截取的画面，可加上 `--now` 立即截图。加上 `--region` 可先框选区域，加上 `--window` 可先选择窗口。
`--timeout` 包括等待标注的时间，默认 120 秒。调用进程断开或超时后，请求结束。
纯文本模式在等待时向标准错误输出一行提示。`--json` 返回版本 1 的结果，其中 `marks` 按编号排序。
有备注的标记会包含 `note` 字段。若有未编号的标记，结果会包含 `unnumbered` 数组。

### 画板

<kbd>Ctrl+W</kbd> 切换白板，<kbd>Ctrl+B</kbd> 切换黑板，<kbd>Ctrl+Shift+B</kbd> 打开“画板和页面”。

![按住 F3 显示所有画板的页面条，松开后切换到选中的页面](docs/demos/showcase/board-peek.gif)

*按住 <kbd>F3</kbd>，选择页面，松开以切换。*

- 命名画板，可使用透明叠层或自己的背景；新画板可基于白板、黑板、方格纸或蓝图创建
- 网格、点阵、横线、等距线和等距点阵，间距可调
- 每块画板有独立的页面和各自的画笔颜色：白板上为黑色，黑板上为白色
- 使用 <kbd>Space</kbd> 加拖动平移纯色画板；状态栏中的 **已移动** 可将画板复位
- 快速跳转槽位：<kbd>Ctrl+Shift+1..9</kbd>
- 复制画板（<kbd>Ctrl+Shift+D</kbd>），将图像添加为页面（<kbd>Ctrl+O</kbd>），或将 PDF 导入为画板

“画板和页面”面板、画板模板和槽位的详细说明见[画板和页面](docs/features.md#boards-and-pages)（英文），PDF 导入见[导入 PDF](docs/features.md#importing-a-pdf)（英文）。

### 捕获与截图

<kbd>Ctrl+Shift+C</kbd> 选择区域后，可复制、保存、两者兼做，或添加到画板。

![区域预览：对截图修边，切换是否包含绘图，然后复制、保存或两者](docs/demos/showcase/capture-review.gif)

*对截图修边，切换是否包含绘图，然后选择复制、保存、两者或画板。*

- 保存全屏截图、截取当前窗口、区域捕获，以及一次捕获所有显示器
- 复制到剪贴板或保存到文件，默认包含您的绘图
- 使用 <kbd>Ctrl+Shift+X</kbd> 从屏幕复制文本（OCR）：拖选屏幕区域，识别出的文字会复制到剪贴板。需要 `tesseract`
- 将当前页面、画板或所有画板导出为 PDF；将页面导出为 SVG；将画板导出为 Markdown
- 将绘图回放保存为 MP4 或 GIF（需要 `ffmpeg`），或将屏幕录制为 MP4（需要 `gpu-screen-recorder`）

所有截图快捷键、文字识别、区域选择器和预览步骤见[捕获](docs/features.md#capture)（英文）。

### 会话与持久化

画板、页面、撤销／重做历史和工具状态在重启后仍会保留。会话持久化默认启用。

- 一个默认会话，以及通过 `--session-file` 指定的命名会话文件
- 可通过叠层中的 **管理会话**、配置器的会话页面、托盘的 **会话设置…** 和 CLI 覆盖项管理
- 完整流程请参阅[会话管理器与持久化](docs/configuration.md#session-manager-and-persistence)（英文）

### 工具栏与界面

<kbd>Ctrl+K</kbd> 可搜索所有操作，<kbd>F1</kbd> 列出快捷键。

- 界面支持英文（English）和简体中文。默认跟随桌面区域设置；可在配置器中或通过 `--language` 切换。参阅[界面语言](docs/configuration.md#interface-language)（英文）
- 浮动工具栏（<kbd>F9</kbd> 切换可见性；<kbd>F2</kbd> 在完整 → 紧凑 → 隐藏之间循环切换），提供简单、常规和高级布局，以及预设槽位和快捷颜色
- 命令面板（也可按 <kbd>Ctrl+Shift+P</kbd>）：搜索并运行所有命令，还可更改、移除或重置命令的快捷键
- 录制快捷键：按住 <kbd>Ctrl</kbd>+<kbd>Shift</kbd> 并点击工具栏按钮
- 快捷参考（<kbd>Shift+F1</kbd>）
- 在本页面或所有画板的文本、便签和步骤标记中查找文本（<kbd>Ctrl+F</kbd>）
- 带调色板和屏幕取色器的颜色选择器（工具栏、选择器或命令面板）
- 可分别配置各项目的状态栏
- 控件会避开您的笔画滑到一旁，工具栏在空闲时变暗
- 深色、浅色或自动主题，强调色，以及减少动态效果

![命令面板打开后，通过搜索查找并运行命令](docs/demos/showcase/command-palette.gif)

*命令面板按名称查找命令，显示其快捷键，并运行命令。*

工具栏布局、命令面板、状态栏和帮助的详细说明见[工具栏、菜单与帮助](docs/features.md#toolbar-menus-and-help)（英文）。

### 多显示器
- 在显示器之间移动叠层焦点：<kbd>Ctrl+Alt+Shift+←</kbd>/<kbd>Ctrl+Alt+Shift+→</kbd>
- 工具栏和状态栏跟随当前显示器；绘图、画板和撤销历史也会随之移动
- 有两个或更多显示器时，状态栏显示当前显示器（`overlay.showActiveOutput`；`overlay.showActiveOutputAlways` 可使其在单显示器时仍然显示）；点击它可移到下一个显示器
- 可通过 `overlay.preferredOutput` 固定输出；未设置或该显示器未连接时，叠层在获得焦点的显示器上打开
- 在一个画布上跨所选显示器绘图（`overlay.useSeveralMonitors`，仅限 layer-shell），并可选择每个显示器一个页面（`overlay.pagePerMonitor`）
- 所有显示器共享一个会话

### 与 ZoomIt 对比

| 功能 | ZoomIt (Windows) | wayscriber |
|---------|------------------|------------|
| 绘图工具 | ✅ | ✅ |
| 画板／背景 | ✅ | ✅ |
| 多行文本 | ❌ | ✅ |
| 自定义字体 | ❌ | ✅ |
| 配置文件 | ❌ | ✅ |
| 帮助叠层 | ❌ | ✅ |
| 缩放 | ✅ | ✅ |
| 休息计时器 | ✅ | ⚠️ 演示计时器，显示在屏幕角落的倒计时 |

## 安装

根据您的环境选择安装方式：

| 您的需求 | 安装方式 |
|----------|-----|
| x64 上的 Windows 11 | [Windows 版 Wayscriber](#windows-版-wayscriber)：发布版安装程序（或便携 zip） |
| Apple 芯片上的 macOS 26 或更新版本 | [macOS 版 Wayscriber](#macos-版-wayscriber)：Homebrew 或发布版的 zip |
| 在 Debian/Ubuntu/Mint/Pop!_OS 上通过 CLI 快速安装并自动更新 | [Debian 和 Ubuntu](#debian-和-ubuntu) |
| 在 Fedora/Nobara 或 RHEL/Rocky/Alma 10+ 上通过 CLI 快速安装并自动更新 | [Fedora 和 RHEL](#fedora-和-rhel) |
| Arch、Manjaro、CachyOS 或其他 Arch 衍生发行版 | [AUR](#arch-linux-aur)；优先选择 `wayscriber-bin` |
| NixOS，或其他发行版上的 Nix 包管理器 | [NixOS 和 Nix](#nixos-和-nix)：项目 flake |
| 不添加软件源，通过浏览器或终端单次安装 Linux 软件包 | [GitHub Releases](#github-releases单次安装) |
| 修改 wayscriber 或在本地构建 Linux 二进制文件 | [从源码构建](#从源码构建) |

对于 CLI 用户，发行版软件源、AUR 和声明式 NixOS 安装是最佳的默认选择，因为它们遵循系统的常规更新流程。通过 `nix profile` 安装的软件包需要使用 `nix profile upgrade` 单独更新。从 GitHub 下载的 `.deb`/`.rpm` 和发布归档不是自动更新渠道；需要新版时，请替换它们。

安装 `wayscriber` 软件包。它包含[配置器](#配置器-gui) `wayscriber-configurator`，因此不再需要 Wayscriber 0.9 中单独的 `wayscriber-configurator` 软件包。

从 Wayscriber 0.9 升级？1.0 版不会自行读取 0.9 的 `config.toml` 或会话。请按照[从 Wayscriber 0.9 迁移](docs/wayscriber-compatibility.md)（英文）中的说明导入一次，并按[停用早期的服务、桌面条目和快捷键](docs/install.md#retiring-earlier-services-entries-and-shortcuts)（英文）停用早期的用户服务、桌面条目和快捷键：`~/.config/systemd/user` 中 0.9 的 `wayscriber.service` 会取代软件包提供的 1.0 单元。

在 Linux 上，叠层需要支持 `wlr-layer-shell` 的 Wayland 会话或 GNOME（在 GNOME 上以最大化窗口打开）。Linux 版 1.0 发布包需要 glibc 2.38 或更新版本。参阅[平台支持](#平台支持)。

[安装与后台设置](docs/install.md)（英文）还介绍了 NixOS 模块和 Home Manager、发布归档、构建依赖和选项、更新与移除，以及可选工具。

### Windows 版 Wayscriber

[Windows 版 Wayscriber](src/Wayscriber.App.Windows/)可在 Windows 11 x64 上运行绘图叠层。它是预览版：每次更改都会在 Windows 上运行测试套件，而渲染、鼠标穿透和全局快捷键仍在真实设备上验证。它每次只能在一个显示器上绘图，尚不支持录屏、选取窗口和跨显示器捕获。

**安装程序。** 从每个[发布版](https://github.com/devmobasa/wayscriber/releases/latest)下载 `wayscriber-v1.0.0-windows-x64-setup.exe`（`1.0.0` 代表发布版本号）并双击运行。无需 `.NET SDK` 或 git 检出。运行前请在 PowerShell 中用 `Get-FileHash .\wayscriber-v1.0.0-windows-x64-setup.exe` 与发布版 `SHA256SUMS` 中对应的行核对。该用户级安装程序将 Wayscriber 安装到 `%LOCALAPPDATA%\Programs\Wayscriber`，添加“开始”菜单快捷方式，并提供可选的 `PATH` 条目和登录时启动选项。卸载时会干净地移除这些条目，同时保留 `%LOCALAPPDATA%\Wayscriber` 中的绘图和设置。

**便携 zip。** 每个发布版也提供 `wayscriber-v1.0.0-windows-x64.zip` 作为便携/手动选项。请在 PowerShell 中将 `Get-FileHash .\wayscriber-v1.0.0-windows-x64.zip` 的结果与 `SHA256SUMS` 中对应的行比较后解压。解压文件夹中的 `wayscriber.exe` 可以直接运行，但会同时打开控制台窗口，且没有启动器和登录时启动；如需通过仓库脚本安装该便携包，也可使用 `global.json` 固定的 `.NET 11 SDK` 运行 `tools/InstallWindowsPreview.cs`，详见[英文 README](README.md#wayscriber-for-windows)。请勿将 `InstallWindowsPreview.cs install` 运行到由安装程序 `.exe` 管理的同一个 `%LOCALAPPDATA%\Programs\Wayscriber` 文件夹中；如需测试手动捆绑包安装，请使用单独的 `--root`。

**从源码构建。** 如需自行构建 Wayscriber 及其设置程序，请在检出目录中使用 `global.json` 固定的 `.NET 11 SDK` 运行 `tools/PublishWindowsPreview.cs` 和 `tools/InstallWindowsPreview.cs`，具体命令见[英文 README](README.md#wayscriber-for-windows)。

发布说明会注明文件是否带有 Authenticode 签名。未签名时，Microsoft Defender SmartScreen 可能在程序首次启动时提示“Windows 已保护你的电脑” - 请先用 `SHA256SUMS` 核对下载，再选择**更多信息**和**仍要运行**。

Wayscriber 将设置、全局快捷键和绘图保存在 `%LOCALAPPDATA%\Wayscriber` 中。正常启动会直接打开绘图叠层并在系统托盘中常驻，按 **Esc** 可隐藏叠层并继续在托盘中静默运行；再次启动同一配置文件会重新打开并聚焦已有实例的绘图叠层。可使用 `--background` 在托盘中静默启动（隐藏控件窗口和恢复的笔迹），使用 `--open-settings` 直接打开设置，或使用 `--controls` 打开精简的控件工具窗口（用于全局快捷键和显示器选择）。在设置 › **诊断** 中可查看当前渲染器和帧耗时，并打开日志文件夹。请参阅 [Windows 捕获与 OCR](docs/windows/capture.md)（英文）和 [Windows 路线图](docs/windows/README.md)（英文）。

### macOS 版 Wayscriber

[macOS 版 Wayscriber](src/Wayscriber.App.Mac/)可在搭载 Apple 芯片且运行 macOS 26 或更新版本的 Mac 上运行。它是预览版：每次更改都会在 macOS 上运行测试套件，而应用本身仍在真实的 Mac 上验证。它每次只能在一个显示器上绘图。可以通过 [Homebrew](https://brew.sh) 从项目的 tap 安装：

```bash
brew install --cask devmobasa/tap/wayscriber
```

也可以从[最新发布版](https://github.com/devmobasa/wayscriber/releases/latest)下载 `Wayscriber-v1.0.0-macos-arm64.zip`，在 `SHA256SUMS` 所在文件夹中用 `grep 'macos-arm64.*\.zip$' SHA256SUMS | shasum -a 256 --check` 核对，打开后将 `Wayscriber.app` 移到“应用程序”文件夹。使用 Developer ID 签名并经过公证的发布版可以像其他应用一样打开。如果发布版的 macOS 文件名为 `…-macos-arm64-unsigned.zip`，它只有临时（ad hoc）签名 - macOS 首次会拒绝打开，请先打开一次，再在“系统设置 › 隐私与安全性”中选择**仍要打开**。如果 macOS 提示应用已损坏，请在终端中清除隔离属性。

```bash
xattr -dr com.apple.quarantine /Applications/Wayscriber.app
```

捕获屏幕需要在“系统设置 › 隐私与安全性 › 录屏与系统录音”中为 Wayscriber 打开权限，然后退出并重新打开应用。macOS 按应用的签名和标识符 `cs.wayscriber.mac` 授予该权限。经过公证的发布版在更新后仍保留该权限；更新未签名版本后，开关可能仍显示已打开但截图失败，请参阅 [Screen Recording on macOS](docs/troubleshooting.md#screen-recording-on-macos)。

正常启动会直接打开绘图叠层，并保留在菜单栏和程序坞（Dock）中。按 **Esc** 可隐藏叠层；点击程序坞图标、从菜单栏选择**绘制**（**Draw**），或按下全局快捷键即可重新打开绘图。使用 `--background` 可在菜单栏中静默启动，不打开控件窗口或绘图叠层。菜单栏还提供**设置…**（**Settings…**）、**显示控件**（**Show controls**）和**绘图快捷键…**（**Drawing shortcut…**）。

Wayscriber 将设置和绘图保存在 `~/Library/Application Support/Wayscriber` 中，日志文件位于其中的 `logs` 文件夹。

### Debian 和 Ubuntu

Linux Mint、Pop!_OS 和其他 Debian 衍生发行版同样使用此方式。

> **Wayscriber 1.0 需要 Ubuntu 24.04+、Debian 13 (trixie) 或更新版本。** 包括 Linux Mint 22+ 和 Pop!_OS 24.04+。发布包需要 glibc 2.38 或更新版本。在较旧的系统上，请使用[源码构建](#从源码构建)。

```bash
sudo apt update
sudo apt install curl gpg
sudo install -d -m 0755 /usr/share/keyrings
curl -fsSL https://wayscriber.com/apt/WAYSCRIBER-GPG-KEY.asc | gpg --dearmor | sudo tee /usr/share/keyrings/wayscriber.gpg > /dev/null
echo "deb [signed-by=/usr/share/keyrings/wayscriber.gpg] https://wayscriber.com/apt stable main" | sudo tee /etc/apt/sources.list.d/wayscriber.list
sudo apt update
sudo apt install wayscriber
```

该软件包会安装 `wl-clipboard`，并推荐安装 Xwayland（配置器在其下运行）和用于[文字识别](docs/install.md#copy-text-from-screen-ocr)（英文）的 `tesseract-ocr`。它取代 Wayscriber 0.9 中单独的 `wayscriber-configurator` 软件包。

如需不添加软件源而单次安装 `.deb`，请参阅 [GitHub Releases](#github-releases单次安装)。

### Fedora 和 RHEL

支持的 Fedora 和 Nobara 版本，或 RHEL、Rocky Linux、AlmaLinux 10+，可使用此方式。

> **Wayscriber 1.0 的预编译 RPM 需要 glibc 2.38 或更新版本。** 适用于 RHEL/Rocky/Alma 10+ 和受支持的 Fedora/Nobara 版本。

```bash
cat <<'EOF' | sudo tee /etc/yum.repos.d/wayscriber.repo
[wayscriber]
name=Wayscriber Repo
baseurl=https://wayscriber.com/rpm
enabled=1
gpgcheck=1
repo_gpgcheck=1
gpgkey=https://wayscriber.com/rpm/RPM-GPG-KEY-wayscriber.asc
EOF
sudo dnf clean all
sudo dnf install wayscriber
```

该软件包会安装 `wl-clipboard`，并推荐安装 Xwayland 和 `tesseract`。它取代 Wayscriber 0.9 中单独的 `wayscriber-configurator` 软件包。

如需不添加软件源而单次安装 `.rpm`，请参阅 [GitHub Releases](#github-releases单次安装)。

### Arch Linux (AUR)

Manjaro、CachyOS 和其他 Arch 衍生发行版同样使用此方式。
推荐 AUR，因为 pacman 会跟踪安装的文件，AUR
助手会负责升级。示例使用 `yay`；如使用 `paru`，将命令中的
`yay` 换成 `paru` 即可。

安装预编译软件包：

```bash
yay -S wayscriber-bin
```

`wayscriber-bin` 安装 Wayscriber 1.0，并取代 Wayscriber 0.9 的 `wayscriber-configurator` 软件包。AUR 中不带 `-bin` 的 `wayscriber` 软件包仍从 Rust 源码构建 Wayscriber 0.9：Wayscriber 1.0 尚无从源码构建的 AUR 软件包，因此 `yay -S wayscriber` 不会安装 1.0。详见 [AUR 软件包名称](docs/release.md#aur-package-names)（英文）。

配置器随软件包提供。可选功能（文字识别、回放导出、屏幕录制、PDF 导入、中文字体、配置器所需的 Xwayland）列为可选依赖。

如果 AUR 不可用或尚未更新到最新发布版，
请改用[发布归档](docs/install.md#release-archive-without-a-package)（英文）。

如果您曾用 Wayscriber 0.9 的直接安装脚本（`arch-install.sh`）安装，请先移除该副本：
`/usr/local` 下的文件优先于软件包在 `/usr` 下的文件。`command -v wayscriber` 可显示实际运行的是哪个副本。

### NixOS 和 Nix

本仓库的 flake 提供 `wayscriber-bin`，即 `x86_64-linux` 的发布构建，包含配置器、桌面条目和 `wayscriber.service` systemd 用户单元。在 NixOS 上请声明式安装；`nix profile` 主要适用于在其他 Linux 发行版上运行 Nix 的情况。`flake.lock` 会固定您选择的标签或分支。

**不安装直接试用：**

```bash
nix run github:devmobasa/wayscriber -- --active
```

`nix run` 不会将 `wayscriber` 加入 `PATH`。

**NixOS：通过 flake 安装。** flake 输入、模块、升级和 Home Manager 见 [NixOS 和 Home Manager](docs/install.md#nixos-and-home-manager)（英文）。

**其他 Linux 发行版上的 Nix。** 在 Ubuntu、Fedora 或其他 Linux 发行版上使用 Nix 时，可以安装到用户配置环境：
```bash
nix profile install github:devmobasa/wayscriber#wayscriber-bin
```

Nix 软件包会将 `wl-clipboard`、`tesseract`、`ffmpeg`、Poppler 和其他辅助程序加入应用的 `PATH`。它不包含 GTK，因此配置器的文件和文件夹选择器在其中不可用。

### GitHub Releases（单次安装）

如果不希望添加软件源，可以直接安装发布包。这些软件包不会自动更新。

在浏览器中：

1. 打开[最新发布版](https://github.com/devmobasa/wayscriber/releases/latest)。
2. 安装适合您发行版的软件包（`1.0.0` 代表发布版本号）：
   - `wayscriber_1.0.0-1_amd64.deb`：Ubuntu 24.04+、Linux Mint 22+、Pop!_OS 24.04+、Debian 13+ 和兼容的更新 Debian 衍生发行版（参阅[版本要求](#debian-和-ubuntu)）
   - `wayscriber-1.0.0-1.x86_64.rpm`：受支持的 Fedora/Nobara 版本以及 RHEL/Rocky/Alma 10+（参阅[版本要求](#fedora-和-rhel)）
   - 配置器包含在同一软件包中。
3. 从应用菜单／启动器启动 **Wayscriber**。
4. 可选：以后按照[后台模式](#后台模式推荐)的步骤切换到后台模式（推荐）。

<details>
<summary>从终端进行相同的单次安装 (.deb / .rpm)</summary>

将 `1.0.0` 替换为所需的发布版本。

Debian/Ubuntu：
```bash
wget https://github.com/devmobasa/wayscriber/releases/download/v1.0.0/wayscriber_1.0.0-1_amd64.deb
sudo apt install ./wayscriber_1.0.0-1_amd64.deb
```

Fedora/Nobara 或 RHEL/Rocky/Alma 10+：
```bash
wget https://github.com/devmobasa/wayscriber/releases/download/v1.0.0/wayscriber-1.0.0-1.x86_64.rpm
sudo dnf install ./wayscriber-1.0.0-1.x86_64.rpm
```

</details>

如需不通过软件包使用发布归档，请参阅[发布归档（不使用软件包）](docs/install.md#release-archive-without-a-package)（英文）。同一发布版还提供 [Windows](#windows-版-wayscriber) 和 [macOS](#macos-版-wayscriber) 下载，以及覆盖所有文件的 `SHA256SUMS`。

### 从源码构建

需要 `global.json` 固定的 .NET SDK（11.0.100）。`global.json` 不会前滚到其他 SDK，因此在检出目录中，`dotnet --version` 必须输出该版本。如果您的发行版没有打包该 SDK，可以使用 Microsoft 的安装脚本将其安装到 `~/.dotnet`：

```bash
curl -fsSL https://dot.net/v1/dotnet-install.sh | bash -s -- --version 11.0.100
export PATH="$HOME/.dotnet:$PATH"
```

克隆仓库，在仓库目录中运行依赖安装和构建命令：

```bash
git clone https://github.com/devmobasa/wayscriber.git
cd wayscriber
dotnet --version
```

安装您的发行版所需的构建依赖（与安装程序的其他选项一起列在[从源码构建](docs/install.md#building-from-source)（英文）中），然后构建并安装：

```bash
./install-local.sh                # build and install ~/.local/bin/wayscriber
```

安装程序不会设置桌面条目或用户服务。请使用 `wayscriber --install-desktop-entry` 和 `wayscriber --install-service` 安装它们（参阅[后台模式](#后台模式推荐)），或在配置器的后台页面中安装。

用 `install-local.sh` 安装后，请在叠层的命令面板中选择**更新内容**。
如果能在 `PATH` 中找到 `wayscriber-configurator`，也可以运行 `wayscriber-configurator --section whats-new`。

[可选工具](docs/install.md#optional-tools)（英文）列出了源码构建和发布归档所需的 `wl-clipboard`、用于文字识别的 Tesseract，以及其他辅助程序。

## 首次启动

安装后运行：

```bash
wayscriber --version
wayscriber --active
```

（如果您使用 `nix run` 而非安装，`wayscriber` 不会出现在 `PATH` 中。请继续使用[安装](#nixos-和-nix)中的 `nix run` 命令。）

叠层显示后：

- <kbd>F1</kbd> 或 <kbd>F10</kbd>：帮助叠层
- <kbd>Shift+F1</kbd>：快捷参考
- <kbd>Ctrl+K</kbd> / <kbd>Ctrl+Shift+P</kbd>：命令面板（搜索 `monitor` 或 `display` 可查找输出相关操作）
- <kbd>F11</kbd>：[配置器](#配置器-gui)
- <kbd>Escape</kbd>：关闭已打开的界面；没有打开的界面时，关闭叠层。Escape 关闭某个界面后，接下来的 400 ms 内会忽略后续的 Escape 按键。

界面默认跟随桌面区域设置。如需选择语言，请按
<kbd>F11</kbd>，打开 **界面 › 语言 / Language**，
或参阅[界面语言](docs/configuration.md#interface-language)（英文）。

首次启动会显示简短的导览卡片：绘图与撤销、颜色与大小、
菜单、命令面板与帮助，以及隐藏方式。若首次独立启动时没有运行后台服务，
导览最后会提供后台模式。
在 Linux 上，如果你在打开叠层前从托盘选择画板，或使用 `--mode` 指定画板，
叠层会先显示该画板。下次打开叠层时如果没有指定画板，就会自动开始导览。
如果你的绘图位于透明叠层，开启穿透或使用穿透绘图快捷键会回到该绘图，并暂停练习。
<kbd>Shift+Escape</kbd> 可跳过导览；在命令面板或菜单中选择
**重播导览** 可重新播放卡片。
导览练习不会改变命令面板中的最近页面列表，即使在练习时退出也是如此。
如果屏幕提问仍然打开，更新后状态栏中的**更新内容**提示会等到你回到绘图后再显示。

导览和提示的具体行为见[功能发现提示与后台模式](docs/features.md#discovery-tips-and-background-mode)（英文）。

日常使用建议设置[后台模式](#后台模式推荐)：切换更快，会话状态也会在多次激活之间保留。

### 获取帮助

- **关于窗口：** `wayscriber --about`
- **检查新版本：** `wayscriber --check-update`、命令面板中的 **检查更新**，
  或托盘菜单。Wayscriber 绝不会自行下载或安装更新。
  自动检查默认关闭；可通过 `daemon.updateCheck`（配置器，
  守护进程页面）开启。在 macOS 和 Windows 上，请使用命令面板。`WAYSCRIBER_DISABLE_UPDATE_CHECK=1` 可在一次运行中禁用所有检查。
  参阅[更新](docs/install.md#updates)
- **检查您的系统：** `wayscriber --doctor` 会输出构建、桌面、每个 Wayland
  协议和门户、辅助程序、服务以及 Wayscriber 使用的文件。
  配置器的诊断页面显示同一份报告，命令面板或托盘中的
  **复制调试信息** 会复制它，便于提交错误报告
- **完整文档：** [docs/README.md](docs/README.md)

## 使用方法

### 后台模式（推荐）

让 wayscriber 在后台运行，通过快捷键切换显示。推荐用于日常使用：切换更快，工作流程更顺畅，并支持会话持久化。

**启用服务：**

软件包提供 `wayscriber.service` 用户单元：

```bash
systemctl --user daemon-reload
systemctl --user enable --now wayscriber.service
wayscriber --daemon-toggle
```

如果从源码构建，请先安装该单元；此命令也会启用并启动它：

```bash
wayscriber --install-service
```

**绑定切换快捷键：**

在合成器或桌面环境中，为 `wayscriber --daemon-toggle` 绑定全局快捷键，例如在 Hyprland Lua 配置（`~/.config/hypr/hyprland.lua`）中：
```lua
hl.bind("SUPER + D", hl.dsp.exec_cmd("wayscriber --daemon-toggle"))
```

传统 Hyprland、GNOME 和 KDE Plasma 的绑定方法、配置器的 **应用快捷键**、合成器自启动、服务命令以及 `--daemon-action` 见[后台服务](docs/install.md#background-service)（英文）；托盘菜单见[系统托盘](docs/install.md#system-tray)（英文）。

如需仅在需要时启动 wayscriber，请运行 `wayscriber --active`；参阅[单次运行模式](docs/install.md#one-shot-mode-alternative)（英文）。

### 截图与导出

| 快捷键 | 操作 |
|----------|--------|
| <kbd>Ctrl+Shift+C</kbd> | 选择区域，再选择复制、保存、两者或画板（`capture_region_interactive`） |
| <kbd>Ctrl+Alt+F</kbd> | 捕获全屏（遵循 `capture.copyToClipboard`） |
| <kbd>Ctrl+Shift+O</kbd> | 捕获当前窗口（遵循 `capture.copyToClipboard`） |
| <kbd>Ctrl+Shift+S</kbd> | 选择区域 → 保存到文件 |
| <kbd>Ctrl+Shift+X</kbd> | 从屏幕复制文本 (OCR) |
| <kbd>M</kbd> | 测量逻辑屏幕区域或窗口，不进行捕获 |
| <kbd>Ctrl+Alt+O</kbd> | 打开截图文件夹 |

所有截图快捷键、区域选择器、预览和文字识别见[捕获](docs/features.md#capture)（英文）；导出见 [PDF 导出](docs/features.md#pdf-export)、[SVG 导出](docs/features.md#svg-export)和[保存回放](docs/features.md#saving-a-replay)（均为英文）。

## 操作参考

按 <kbd>F1</kbd> 可查看完整的应用内操作速查表。[docs/shortcuts.md](docs/shortcuts.md) 列出了所有默认按键。

### 常用快捷键

| 操作 | 按键 |
|--------|-----|
| 手绘画笔 | 拖动 |
| 箭头 | <kbd>Ctrl+Shift</kbd> 加拖动 |
| 矩形 | <kbd>Ctrl</kbd> 加拖动 |
| 直线 | <kbd>Shift</kbd> 加拖动 |
| 椭圆／圆 | <kbd>Tab</kbd> 加拖动 |
| 文本模式 | <kbd>T</kbd> |
| 荧光笔 | <kbd>H</kbd> |
| 激光指示（渐隐笔迹） | <kbd>L</kbd>，然后拖动 |
| 选择／移动 | <kbd>Alt</kbd> 加拖动，或 <kbd>V</kbd> |
| 撤销／重做 | <kbd>Ctrl+Z</kbd> / <kbd>Ctrl+Y</kbd> |
| 清空全部 | <kbd>E</kbd> |
| 颜色键 | <kbd>R</kbd> <kbd>G</kbd> <kbd>B</kbd> <kbd>Y</kbd> <kbd>O</kbd> <kbd>P</kbd> <kbd>W</kbd> <kbd>K</kbd> |
| 大小 | <kbd>+</kbd> / <kbd>-</kbd> 或滚轮 |
| 切换白板 | <kbd>Ctrl+W</kbd> |
| 切换黑板 | <kbd>Ctrl+B</kbd> |
| 切换冻结 | <kbd>Ctrl+Shift+F</kbd> |
| 放大／缩小 | <kbd>Ctrl</kbd> 加滚轮 / <kbd>Ctrl+Alt</kbd> 加滚轮 / <kbd>Ctrl+Alt</kbd> 加 <kbd>+</kbd> / <kbd>Ctrl+Alt</kbd> 加 <kbd>-</kbd> |
| 命令面板 | <kbd>Ctrl+K</kbd> / <kbd>Ctrl+Shift+P</kbd> |
| 帮助 | <kbd>F1</kbd> |
| 退出 | <kbd>Escape</kbd> |

完整列表见[快捷键](docs/shortcuts.md)（英文）。

## 配置

配置文件：`~/.config/wayscriber/config.json`（`$XDG_CONFIG_HOME/wayscriber/config.json`）

开始使用时不需要配置文件：每项设置都有默认值，配置器会在您保存时创建该文件。

**查看当前生效的所有设置：**
```bash
wayscriber --print-config
```

**或使用 [GUI 配置器](#配置器-gui)：**
```bash
wayscriber-configurator   # from a package; or press F11 in the overlay
```

**`config.json` 示例：**
```json
{
  "schemaVersion": 1,

  "drawing": {
    "defaultColor": "red",
    "defaultThickness": 6
  },

  "keybindings": {
    "tool.pen": ["F"],
    "edit.undo": ["Ctrl+Z", "MouseBack"]
  }
}
```

快捷键使用稳定的命令 ID，例如 `tool.pen`；空列表会取消命令的绑定。鼠标侧键绑定为 `MouseBack`、`MouseForward`，以及 `MouseExtra1` 到 `MouseExtra4`。

完整参考见 [docs/configuration.md](docs/configuration.md) 和[文档索引](docs/README.md)。

其中包括文件格式与备份、[拖动工具映射](docs/configuration.md#drag-tools)、[快捷颜色](docs/configuration.md#quick-colours)、[会话](docs/configuration.md#session-manager-and-persistence)、[数位板](docs/configuration.md#experimental-native-tablet-input)和[触摸](docs/configuration.md#touch)输入，以及[界面语言](docs/configuration.md#interface-language)（均为英文）。

### 配置器 (GUI)

`wayscriber-configurator` 是设置窗口，使用 Avalonia 构建，随主软件包提供。可随时从叠层按 <kbd>F11</kbd> 或在托盘菜单中选择**设置**打开；通过软件包安装时也可运行 `wayscriber-configurator`。[源码构建](#从源码构建)只安装 `wayscriber`，设置程序位于其发布文件夹中的 `configurator/wayscriber-configurator`。它在 Xwayland 下运行。

它涵盖 `config.json` 和 `styles.json`：界面语言和主题、叠层、绘图和箭头默认值、工具栏、点击高亮、输入提示、穿透、截图与 PDF 导出、画板和模板、会话、数位板与触摸、颜色配置、预设和颜色，以及快捷键。其后台、守护进程和诊断页面用于设置服务、切换快捷键和系统检查。

完整参考：[设置窗口](docs/features.md#settings-window)。

## 故障排查

重启后后台进程未启动、服务无法启动、KDE Plasma 上叠层模糊、叠层未出现、配置问题、捕获日志、环境变量和性能调优，见[故障排查](docs/troubleshooting.md)（英文）。

## 参与贡献

贡献原则：wayscriber 以礼物交换的方式分享，而不是合同。欢迎提出请求，但不保证完成时间，也不承担支持义务。完整原则见 https://wayscriber.com/docs/ethos/gift-exchange.html

在仓库根目录构建、测试并检查格式：

```sh
dotnet build Wayscriber.slnx -c Release -warnaserror
dotnet test Wayscriber.slnx -c Release
dotnet format Wayscriber.slnx --verify-no-changes
tools/check-ci.sh    # the local CI lane, before every commit
```

- [CONTRIBUTING.md](CONTRIBUTING.md) 说明开发环境、代码规则和拉取请求；[SECURITY.md](SECURITY.md) 说明如何私下报告安全漏洞。
- [文档索引](docs/README.md)列出了用户文档。
- 本 README 中的录屏在隔离的测试合成器中录制，而非真实桌面。

未来计划在 [GitHub issues](https://github.com/devmobasa/wayscriber/issues) 中跟踪。

## 许可证与致谢

**MIT 许可证**。参阅 [LICENSE](LICENSE)。捆绑组件保留各自的许可证；参阅 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

### 致谢

- 灵感来自 Mark Russinovich 的 [ZoomIt](https://learn.microsoft.com/en-us/sysinternals/downloads/zoomit)
- 为 Linux（使用 Wayland 的发行版）构建
- 从 [Gromit-MPX](https://github.com/bk138/gromit-mpx) 获得相近思路
- 使用 [.NET](https://dotnet.microsoft.com/) Native AOT、用于绘图的 [SkiaSharp](https://github.com/mono/SkiaSharp) 和 HarfBuzz，以及用于配置器的 [Avalonia](https://avaloniaui.net/)
