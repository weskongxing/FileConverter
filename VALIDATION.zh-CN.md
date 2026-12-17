# File Converter 开发版验收记录

## 1.0.0 · 发布前检查 · 2026-12-17

- 隔离目录恢复 5 项依赖，核心测试通过 76 个预设往返、17 种格式、管道隔离、锁定 XML 时两种写入路径回滚、菜单恢复和损坏输入保护。
- Full 和 Lite 未签名构建均通过三阶段清单检查。只读解包验证 EXE 内嵌 MSI 及每个指定组件的 SHA-256，检查显示版本 1.0.0、内部版本 1.3.0、禁用 Restart Manager 和自动重启。
- 本地模拟测试覆盖临时草稿标签、错误目标、错误摘要、附件上传后暂停与验收后发布。没有执行真实签名或远端发布。模拟验证不代替生产环境联调。
- 未执行真实 Office 自动化、桌面升级、Explorer 交互或证书迁移。NetOffice 还原仍有 NU1701 兼容性警告。以下为旧开发版历史记录。

## 1.2.9 · 2026-12-17

- 1.2.8 升级日志显示 Restart Manager 关闭应用并报告无法关闭 Windows 资源管理器。清理安装前残留的 Explorer 后，桌面和任务栏窗口恢复响应，UI Automation 确认开始和搜索可用。
- InstallerDesktop.ps1 只读检查 Lite、Full 最终 EXE 内嵌的 MSI，验证 ProductVersion=1.2.9、MSIRESTARTMANAGERCONTROL=Disable、REBOOT=ReallySuppress。未在刚恢复的桌面上重跑覆盖安装，尚需隔离环境验证占用文件时的升级。

## 1.2.8 · 2026-12-17

- SetupRecovery.ps1 使用注入的忙碌状态和返回码验证 1618 后自动恢复、等待取消、1603 不重试、两种语言的等待提示及 8 个错误码。测试窗口使用本机已装的 1.2.7 版本号验证 Lite 同版本识别及 Full 区分。
- WinRT 当前用户包查询返回健康状态 True，外部路径为 C:\Program Files\FileConverter。未覆盖本机已有安装，未实际执行同版本 MSI 修复、启动按钮或真实 MSI 冲突。
- 两版 Compact.ps1 均通过菜单切换、导入及页面切换。两份最终安装包的 SetupButtons 和 SetupPaint 通过，分别覆盖失焦按钮和中英文各 18 次安装选项切换。

## 1.2.7 · 2026-12-16

- 已注册 1.2.6 现代扩展的本机，安装目录和构建目录的 Lite 均在首次右键时以代码 1 退出。ShellLifetime.ps1 确认旧进程持有扩展包身份，仅创建注册 COM 对象就能复现，无需切换设置。
- 删除主程序清单中的 msix 绑定后，Lite 与 Full 均报告 unpackaged，分别通过 3 次已注册 COM 服务激活。Lite 在升级前用新版程序右键 4 轮通过。
- 所有用户 Lite 从 1.2.6 原位更新至 1.2.7，安装返回 0，配置文件 SHA-256 不变，主程序和扩展版本均为 1.2.7.0。
- 安装目录复测通过 3 次 COM 激活。Focus.ps1 -Cycles 6 -RequireRegisteredMenu 六轮均在 Explorer 发现菜单，程序持续响应。使用隔离配置切换开关，另用 ShellTest 读取同一配置确认现代和经典菜单在 14 项和 21 项间切换，并执行 To Jpg 生成输出。前台受限时向测试窗口补发焦点消息。Full 未覆盖本机 Lite 安装。

## 1.2.6 · 2026-12-16

- Lite 和 Full 均通过 SetupButtons.ps1 的深色失焦安装、取消、浏览按钮上下边缘检查。Lite 中英文各 18 次安装选项重绘通过。
- Full 托盘在 125% 缩放时，深浅模式客户区均为 185 × 143，上下各 6 像素，退出可用。
- 两版 Compact.ps1 均通过 11 次开关读回、更多导入和 4 轮设置与预设切换。
- Full 的 Focus.ps1 分两次对临时 PNG 右键 4 轮和 2 轮，应用持续响应。前台受限时补发激活和失焦消息。本机未注册测试扩展，Explorer 探针返回 10，另由 ShellTest 直接加载同版 DLL，验证现代及经典菜单 14 / 21 项交替，最后通过现代命令执行 To Jpg 并检查输出。
- 本机未稳定复现用户所报退出，未验证用户环境下注册扩展与实际 Explorer 的完整联动。新增 UI-errors.log 时间、版本和异常来源记录。

## 1.2.5 · 2026-12-16

- 两版 Compact.ps1 均通过 11 次开关即时读回、现代及经典菜单枚举、更多导入和 4 轮页面切换。与身份包回滚并行时启动失败，分开测试通过。
- Window.ps1 测得两组任务右侧偏差为 1 像素。最终托盘两种主题的窗口和客户区均为 185 × 152，退出验证通过。
- 当前用户 Full 安装与卸载通过。Full 文件复制时和 Lite 注册时取消，均返回 1602，未检测到快捷方式、可执行文件、经典菜单和身份注册残留。尚未验证管理员及跨范围回滚。
- 真实拖放验证未完成。模拟源被遮挡或无法结束 OLE 拖放，已清理测试进程。

## 1.2.4 · 2026-12-16

- Full 原裁剪版在创建 WinRT 接口表时出现空引用。另一次原生访问冲突指向 Render 内的 UIElementCollection.Clear。取消裁剪并改用页面容器替换，避免导航回调中同步清空控件。
- 两版分别通过 Compact.ps1，连续切换 11 次，现代及经典菜单从 21 项变为 14 项，验证更多导入，随后交替打开预设和设置 4 轮。早期自动化偶发无法获取 TogglePattern，重新查询控件后分别复测通过。
- Full 通过 Pages、Window 和 TrayMenu。两组实际转换的取消按钮右边界相差 1 个物理像素，验证明暗托盘和退出。
- 两版均通过当前用户交互安装及卸载，检测到中间进度和 100%，桌面、开始菜单快捷方式创建成功，卸载后桌面快捷方式消失。未测试管理员全局安装。

## 1.2.3 · 2026-12-16

- Full 和 Lite 的 SetupLogo.ps1 测试通过，均含 22 档 ICO，矢量绘制尺寸 64、96、128、256 像素。核对了安装器、Full 标题栏和关于弹窗。Pages.ps1 切换转换预设时 UI Automation Select 报空引用，整套遍历未通过。

## 1.2.2 · 2026-12-16

- tests/SetupPaint.ps1 使用两种初始底色比较每次重绘结果。旧版 Full 1.2.1 首行失败，新版 Full 和 Lite 各通过中英文各 18 次切换。核对了深色界面，未在 VMware 内测试。

## 1.2.1 · 2026-12-16

- Full -Interactive -Upgrade120 从旧 Lite 用户目录升级，旧主程序已移除。Lite -CustomPath 安装卸载通过。两次均未检测到终端窗口。深色、系统绿色、中文和 fr-FR 回退英文已核对。跨范围提权流程未实测。

## 1.2.0 · 2026-12-16

- 已核对三行选项和展开截图。Lite 切换自定义、全局、为我安装后验证路径控件显隐和默认安装，Full 验证自定义路径。安装及卸载均返回 0，未检测到终端弹窗。未执行管理员全局安装。

## 0.1.10 · 2026-12-16

- Lite 默认用户目录和 Full 中文带空格自定义目录均通过交互安装与卸载，退出码均为 0，未检测到终端窗口。卸载后检查了主程序、经典菜单和现代菜单注册，均已清除。
- 已验证切换全局安装后默认路径指向 Program Files，并检查两个 MSI 的双范围属性。当前测试进程无管理员权限，尚未实测全局安装及跨账户使用。

## 0.1.9 · 2026-12-16

通过 tests/Install.ps1 -Interactive -Edition Full 和 Lite 分别执行实际安装、卸载，点击自定义安装器按钮并核对应用启动、右键注册和配置。四次操作退出码均为 0。tests/SetupWindow.ps1 监听 EVENT_OBJECT_SHOW，两种终端窗口类 ConsoleWindowClass 和 CASCADIA_HOSTING_WINDOW_CLASS 显示计数均为 0。两版均有 10 个文件完成压缩。检查 Full 中文版安装首页截图。未覆盖其他电脑、旧版卸载器或系统安全提示。

## 0.1.8 · 2026-12-16

| x64 版本 | EXE 字节 | 安装目录文件字节 | 本机 compact 报告的存储字节 |
|---|---:|---:|---:|
| Lite | 72441064 | 227988214 | 112969158 |
| Full | 81124584 | 253352448 | 138333392 |

- 两个 EXE 内嵌的 MSI 均通过 SHA-256 比对。存储量是本机对 10 个程序文件使用 LZX 后的结果，不含用户数据、系统运行时及安装缓存。
- tests/Runtime.ps1 分别模拟只有 hostfxr、没有共享框架和空运行时目录。普通启动和直接预设转换均出现提示，取消后退出。确定按钮以测试回调捕获微软直链，另用 HTTP HEAD 验证 301 跳转到 .NET Runtime 10.0.16 win-x64 EXE 并返回 200，未自动运行安装文件。
- 使用包含中文和空格的路径执行 PNG 到 JPG 转换。Lite 进程加载系统 Microsoft.NETCore.App 10.0.16 的 coreclr.dll，Full 在隔离环境中加载应用目录的 coreclr.dll。
- 两版均执行 tests/Window.ps1、tests/Compact.ps1，覆盖统一窗口、历史、托盘、完整和精简菜单及导入。Full 另验证后台转码及 MP4 解码。核心测试 17 种输出通过。菜单调用采用原生 COM 宿主。
- Lite 保留独立的 WinRT.Runtime 和应用程序集，并让 FileConverter.App.pri 与实际 WinUI 进程同名。安装测试检查资源索引和运行时文件，使用 -TestMenu 从安装目录启动与验证导入。
- 最终安装包执行 Lite → Full → Lite 后卸载，三次安装和卸载均返回 0，用户配置校验通过，无程序、现代身份或经典菜单残留。一轮固定等待 3 秒的导入检查未通过。改为轮询 UI 后整轮复测通过，三次观测耗时分别为 479、760、525 毫秒。
- 尚未在独立 Windows 10 电脑、无 .NET 的全新系统或完整 Office 环境实测。裁剪构建对反射和 NetOffice 有警告，保留 COM 互操作和 XML、JSON 相关模型。

## 0.1.7 · 2026-12-16

- tests/Compact.ps1 使用独立配置启动设置页，通过 Shell_NotifyIconGetRect 检查托盘图标并核对延迟关闭说明。切换精简菜单后设置自动保存。COM 测试宿主对 PNG 样本读取到现代和经典菜单分别从 21 项变为 13 项，调用现代菜单第 13 项“更多”后，已有窗口显示选中文件，没有自动转换。
- tests/Background.ps1 通过直接预设启动，检查托盘及关闭弹窗的两个按钮。先点击取消，再次关闭并选择后台隐藏，窗口隐藏后完成 MP4 转换、自动退出并通过解码检查。
- tests/Install.ps1 使用 EXE 在本机静默安装、卸载，退出码均为 0。核对经典菜单、现代身份、程序及用户配置。内嵌 MSI 与打包输出的 SHA-256 一致。尚未在其他电脑或沙盒测试，也未通过实际 Explorer 窗口点选菜单。
- 核心测试 17 种输出格式通过。解压版 ZIP 的 508 项通过 CRC 校验。

## 0.1.6 · 2026-12-16

- 使用内置 FFmpeg 生成实时 3 秒测试流，以 0.01 秒间隔加速上报。旧模式的未读 stdout 在 4003 字节时阻塞，6 秒超时。移除进度管道后用时 2.94 秒。
- 核心测试通过 17 种输出、18 项并发重名保护、等待中取消、取消后复用队列和 6 页 PDF 跨批次页序。静默编码期间连续请求取消，三轮从请求到清理完成分别为 32、19、22 毫秒。启用成功后删除源文件的预设，取消后 SHA-256 保持一致。
- tests/Cancel.ps1 使用 829467520 字节的 MKV 转 MP4。UI Automation 调用取消后，82 毫秒内移除暂存文件，337 毫秒内显示已取消，源文件 SHA-256 未变。时间为本机单次观测。
- tests/Window.ps1 与 tests/Background.ps1 验证统一进度、历史记录、托盘后台转换和 MP4 解码。COM 宿主对 PNG 样本枚举出 21 个现代和 21 个经典命令。
- MSI 版本回读为 0.1.6，两个 ZIP 均通过 CRC 检查。与 0.1.5 相比，解压目录从 389.2 降至 326.3 MiB，MSI 从 129.1 降至 102.6 MiB，解压版 ZIP 从 193.1 降至 130.5 MiB。ZIP 改用 Optimal 压缩。未实测本版全新安装、光盘和 Office 自动化。

## 0.1.5 · 2026-12-16

对已签名扩展运行 tests/Shell.cmd。PNG 样本的现代菜单枚举出 21 个直接命令，均无下级命令，经典菜单返回 21 个命令。尚未在目标机器上验证安装后的 Explorer 展示。

## 0.1.4 · 2026-12-16

本机未复现另一台设备的 0.1.3 安装错误。0.1.4 正常安装及 FC_CLASSIC_ONLY=1 安装均验证主程序、经典菜单及三个 CRT 文件，分别验证现代身份存在与不存在。两次安装和卸载均返回 0，卸载后无新版 AppX、经典菜单和程序文件，既有配置哈希不变。未在目标沙盒验证。

## 0.1.3 · 2026-12-16

tests/Shell.cmd 递归枚举 PNG 样本的现代命令树，三级分别为 10、10、3 行。经典菜单逐级检查上限和唯一命令 ID。两种接口都保留 21 个命令。未验证实际 Explorer 的嵌套悬停及回退行为。

## 0.1.2 · 2026-12-16

原生 COM 测试 tests/Shell.cmd 使用 PNG 样本检查现代菜单共 10 项且包含“更多预设…”，经典菜单保留 21 个命令且设置了 10 倍系统菜单行高。tests/Chooser.ps1 在隔离配置下验证 WinUI 列表能滚动到底部、返回顶部并选择 To Jpg，两个输入均成功输出。未实测安装后的 Explorer 点击链路和不同 DPI 下的经典菜单可见行数。

## 0.1.1 · 2026-12-16

- tests/Pages.ps1 的 -Folder 用例将两个 PNG 一起转为 GIF，第一项使用指定目录，第二项保留源目录，两份结果均存在。
- tests/Window.ps1 在独立临时配置中连续提交两次转换，检查单窗口和两个结果，随后重启程序、删除一条历史、确认全部删除，验证输入及两个输出均保留。首次运行遇到额外主窗口，随后两次运行均通过。
- -Switches 检查深色模式下的开关与图标，-Appearance 检查材质、语言和颜色保存。常规窗口测试检查关于弹窗的仓库链接。
- 核心测试通过 17 种输出读取检查，并验证指定目录及空目录的处理。

## 0.1.0 独立版本 · 2026-12-16

Windows 11 x64 隔离界面测试通过。使用 tests/Pages.ps1 的 -Numeric 用例将并发数输入为 7，再点击同一张卡片的空白位置，检查键盘焦点和 Settings.user.xml。-Appearance 用例依次选择 Mica Alt、亚克力、细亚克力、纯色和 Mica，切换浅色与英文，打开取色器并关闭跟随系统，验证颜色以 #RRGGBB 保存。普通用例检查导航、设置开关和关于弹窗。新版发布目录为 Installer/bin/app。以下 2.2.x 记录仅供历史对照。

## 2.2.1 开发版增量回归

2026-12-16，Windows 11 x64。使用隔离配置，验证了单文件格式切换和整组重设、开关自动写入、关于弹窗、同一进度窗口接收两次转换、隐藏进度后继续转换 25 秒 MKV 并自动退出、MP4 完整解码。核心对照重新完成 76 项 XML、18 个同名输出和 17 种格式检查，下列原有差异仍适用。未实测资源管理器重启后的托盘恢复、所有弹出控件的滚动条和各类编码参数的逐项覆盖。

在仓库根目录使用 Windows PowerShell 运行以下脚本。

```powershell
$exe=(Resolve-Path Installer/bin/full/FileConverter.exe).Path
./tests/Pages.ps1 -Exe $exe -Screens "$pwd/artifacts/screens"
./tests/Pages.ps1 -Exe $exe -Screens "$pwd/artifacts/screens" -Grouped
./tests/Background.ps1 -Exe $exe
```

## 2.2.0 基线记录

2026-12-15，Windows 11 x64 build 26300。基线为 Tichau/FileConverter 的 5dce6c0980635e3a6ae8d8acff235bcc9b1441a4。总体结论为开发版可运行，完整功能对齐尚未通过验收。

## 构建和依赖

Release 解决方案构建 0 错误、12 警告，包含旧版 NetOffice 1.7.4.11 的 NU1701 兼容警告。应用采用 .NET 10、Windows App SDK 2.7.2、Magick.NET 14.17.2。旧 Application 工程、WPF 页面、SharpShell、Markdown.Xaml 和 WpfAnimatedGif 已退出产品构建。扫描 src 下 C#、项目文件、XAML 及自包含目录，未检出旧 UI 项目依赖及对应实现 DLL。ResX 的标准格式元数据仍含 Forms 类型名称。tests/Reference.cs.txt 仅在原版目录初始化 WPF 运行环境，未编入新版。

## 对照结果

在独立目录用 .NET Framework 4.8 编译原版，日志路径隔离。将 tests/Reference.cs.txt 作为 C# 源文件，引用原应用程序集及其依赖编译为 Reference.exe，放在原版输出目录。对照入口直接调用原版转换作业。用同一 BMP 及原版 PNG 运行以下命令，三个路径均指向基线目录。

```powershell
dotnet run --project tests -c Release -- sample.bmp sample.png Reference.exe
$sample = python tests/Office.py
dotnet run --project tests -c Release -- --office $sample
```

| 项目 | 结果 |
|---|---|
| XML、分组 | 76 项预设名称及顺序往返一致，6 个混合输入分为 4 组 |
| 队列 | 18 个同名输出路径互异，源哈希保持，入队前取消、临时文件清理、无效输入保护通过 |
| 字节相同 | AAC、AVI、FLAC、GIF、JPG、MP3、MP4、WAV、WebP |
| 解码结果相同 | MKV、OGG、WebM 的测试流，PNG 的 RGBA，PDF 样本第一页渲染 |
| AVIF | RGBA 通道平均绝对差 0.002，最大 1，未规定可接受阈值 |
| ICO | 平均差 63.668，最大 255。原版样本解码为不透明，新版保留透明通道，需确认旧阅读器兼容性 |
| OGV | 原版样本严格解码出错，新版校验后使用 -g 1 重试可解码。无法证明内容等价 |
| Office | 自动生成的 DOCX、XLSX、PPTX 分别通过本机 Office 导出 PDF，未对照复杂版式 |

上述 17 种输出都能读取。比较项由程序记录，差异不会全部触发非零退出码。单个样本不覆盖所有预设组合。

## 集成结果

- UI Automation 检查了主页、任务、预设、设置、关于。两次独立提交得到同一个进度窗口和两份输出。此用例未覆盖长时间同时运行。
- tests/Shell.cmd 加载实际 DLL，PNG 的现代和经典接口各有 21 项。tests/Explorer.ps1 在真实资源管理器中找到现代“应用扩展”下的 File Converter，符合现代菜单入口可见性要求。首层与“应用扩展”均可接受，仅在“显示更多选项”内出现仍不合格。实际点击预设并完成转换另行验证。支持自定义的系统可通过个性化设置调整位置，参见[微软菜单变更说明](https://blogs.windows.com/windows-insider/2026/08/17/improving-file-explorer-context-menu-faster-simpler-and-more-customizable/)。未修改用户的菜单偏好。
- MSI 复测安装和卸载退出码均为 0。新版应用身份、经典注册和主程序已清除。开发身份目录下仍有空的系统元数据目录。正式签名未验证。
- 未覆盖 Windows 10 实机、原版与新版双向安装顺序、升级回滚、硬件编码、实体光驱、全部长路径边界、占用和拒写、中途取消及全部源文件后处理。界面以中文为主，完整多语言、辅助功能及自动升级仍待完善。

## 2.2.0 产物 SHA-256

- FileConverter-x64.zip  `653254BFB875A415C939215DBF4BA11D1E9339F106625EDE668D6F751E9FF9E9`
- FileConverter-x64.msi  `AB978F84EF65C99BD6B1E2EE17C6BD0BD5CC0CC709D85AD9F371855F13D622AE`
