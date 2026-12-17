# File Converter

[新会话交接](HANDOFF.zh-CN.md) · [开发与测试手册](DEVELOPMENT.zh-CN.md)

基于 [Tichau/FileConverter](https://github.com/Tichau/FileConverter) 的独立版本，基线为 `5dce6c0`。面向 Windows 10 1809 及以上、Windows 11 x64。当前验证范围和已知差异见 [测试记录](VALIDATION.zh-CN.md)。

本项目从 0.1.0 开始独立编号。早期 2.2.x 测试安装包的版本号较高，安装程序会阻止直接降级。可使用独立解压目录运行，先退出先前启动的同身份实例。保留 2.2.x 的用户配置和原有预设。

## 1.0.0

发布版本为 1.0.0。为兼容 1.2.x 开发版的原位升级，Windows Installer 和扩展包的内部升级版本为 1.3.0 和 1.3.0.0。

构建前在仓库根目录执行 `./Installer/RestoreMiddleware.ps1`。脚本从固定上游提交恢复运行依赖并验证 SHA-256。已有文件校验通过时无需联网。

## Code signing policy

[Code signing policy](SIGNING.md) · [Windows CI](https://github.com/weskongxing/FileConverter/actions/workflows/windows.yml)

## 安装版本

安装根目录只保留启动器 `FileConverter.exe`、卸载程序 `Uninstall.exe`、`LICENSE.md` 和 `App`。请使用根目录启动器运行两版。双击安装目录中的 `Uninstall.exe` 可打开 Windows 卸载确认窗口，取消不会卸载。解压版没有 MSI 安装记录，退出程序后可直接移除解压目录。应用、运行库、转换工具和扩展位于 `App`。独立语言资源集中在 `App/Languages`，发布时保留简体中文和英文。WinUI 另需固定的 `App/zh-CN` 和 `App/en-US` 原生资源查找路径，请勿删除。

两版均支持 Windows 10 / 11 x64，共用配置、预设、历史和安装目录。请先退出应用，再安装所选版本。可同版本互换，后安装的版本替换前一版。

- **Lite** 使用系统的 Microsoft.NETCore.App 10.0 x64，不捆绑 .NET 10。请使用快捷方式、右键菜单或 FileConverter.exe 启动。若找不到兼容运行时，点击“确定”会在默认浏览器打开[微软 .NET 10 x64 运行时直链](https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe)。运行下载的安装程序后重新打开应用。点击“取消”直接退出。
- **Full** 带有应用专用的 .NET 10 x64 运行时，可离线使用。运行时随应用一起升级或移除。
- 两版均包含 WinUI 和转换引擎，安装时仅对指定应用文件尝试 NTFS 压缩。文件系统不支持时仍可安装。Office 文件转换仍需本机安装相应 Office 应用。

## 安装范围和位置

“为我安装”使用 %LOCALAPPDATA%\Programs\FileConverter。“为所有用户安装”使用 %ProgramFiles%\FileConverter，需要管理员批准。“自定义安装”仅为当前用户安装，请选择空的本地目录或尚未创建的子目录，路径长度上限为 200 个字符。安装器自动读取系统应用主题、强调色和语言，中文以外使用英文。

同范围升级由 MSI 自动替换旧版。切换范围时等新版安装提交后才移除旧范围版本，保留个人配置。静默更新沿用已注册路径。全局安装共享程序文件、开始菜单快捷方式和经典菜单注册。Windows 11 现代菜单按用户注册，其他账户可在设置中重试注册。

## 右键菜单

Windows 11 现代菜单直接列出适用的转换预设，排列、滚动及显示位置由资源管理器控制。经典菜单保留预设分组。

“设置 → 启动和行为 → 精简右键菜单”默认关闭。切换后下次打开菜单立即生效，无需重启。开启后，两种菜单按预设顺序保留最多 12 个适用预设。第 13 项为“配置转换预设…”。超过 12 个预设时，第 14 项为“更多”，点击会将选中的文件导入文件转换页，保留当前文件列表，等待手动开始转换。

### 安装诊断

0.1.4 起，MSI 安装主程序时无需启动 WinUI 窗口。开发包在 Windows 11 环境尝试注册现代菜单，失败时仍会安装经典菜单。可在设置中查看注册提示并重试。安装程序不会自动启用开发者模式。

运行 `FileConverter-1.0.0-Lite-Setup-x64.exe` 或 `FileConverter-1.0.0-Full-Setup-x64.exe`。安装程序禁用 Windows Installer 的重启管理器交互，避免自动关闭资源管理器。若安装完成后提示重启，请先保存工作再手动重启 Windows。安装窗口显示当前版本与三种安装方式。检测到相同版本和类型时可直接启动或修复安装。Windows Installer 忙碌时每两秒重试，最长等待五分钟，等待时可以取消。安装进度按解包字节数、MSI 文件操作和注册阶段加权显示。安装完成后在桌面和开始菜单创建 File Converter 快捷方式。安装中只显示取消按钮。取消请求由 Windows Installer 在提交前处理，压缩或注册过程中可能需要等当前操作完成。点击安装后，程序在后台静默调用 Windows Installer，并通过无控制台的辅助程序压缩文件和注册菜单。出现错误时可从界面查看日志。退出时清理临时安装包。支持 `/quiet` 静默安装、`/classic-only` 仅安装经典菜单和 `/uninstall` 卸载。详细日志位于 `%TEMP%\FileConverter-*.log`，现代菜单注册异常记录在 `%TEMP%\FileConverter-Registration.log`。

## 输出和历史

分组与单文件参数都支持填写输出目录或浏览选择目录。主页中留空时使用源文件所在目录。右键菜单继续沿用预设的路径模板。

历史任务按完成时间倒序展示，记录在当前用户配置目录的 History.json 中，包含输入和输出路径。单条删除和全部删除只清理本地记录，保留文件。当前会话的进度窗口独立于历史记录。

## 外观和布局

可选简体中文、English 或跟随系统。跟随系统时，简体中文环境使用简体中文，其他环境默认使用英语。浅色、深色和系统主题均可使用。可选 Mica、Mica Alt、亚克力、细亚克力、纯色。新配置默认使用 #0078D4。点击强调色色块可以输入 RGB 或十六进制颜色，也可以选择跟随系统。颜色需点应用确认。数字设置可按 Enter 或点击空白处提交。

## 使用

解压完整自包含目录，启动 FileConverter.exe。主页可添加不同格式的文件，按兼容预设分组转换。历史任务仅显示成功完成的转换，来自资源管理器的后续转换复用同一进度窗口。Office 转换需要对应的桌面应用。

资源管理器集成需要运行 EXE 安装包。Windows 11 现代右键菜单可在首层或“应用扩展”中显示 File Converter。支持自定义菜单的系统可在“设置 → 个性化”中调整位置。本地未签名开发包使用开发清单，需要开发者模式。Actions 菜单签名版可在 Windows 11 安装时选择信任证书，核对构建记录中的指纹再授权。选择“否”仅安装经典菜单。此信任适用于整台电脑以及同一证书签名的其他软件。卸载需允许管理员清理安装器添加的信任。仅 Identity.msix 使用自签名，EXE 和 MSI 未签名，Windows 可能提示未知发布者。相同证书升级无需重复导入，换证时必须再次确认。无需为运行解压版导入证书。现代菜单扩展使用独立包身份 `weskongxing.FileConverter`，WinUI 主程序以非打包进程运行，配置位于 `%LOCALAPPDATA%\weskongxing\FileConverter`。请勿将测试包作为正式版本发布。

## 分组与后台转换

添加文件后，右上角可继续选择文件。使用组标题中的格式菜单可统一设置整组，单独修改文件格式时组标题会显示“自定义”。组参数作用于同一预设的文件，混用多个预设时先选择要调整的预设。文件行的“应用”仅修改该文件。移除操作仅影响待转换列表。

设置更改后自动写入。降低并发数时，已开始的作业继续运行，队列按新上限补位。应用启动即显示托盘图标，直接从资源管理器转换时也会显示。左击可恢复窗口，右击可打开历史任务或在转换期间取消任务。关闭进度窗口时，“取消”仅关闭提示，“后台隐藏”会保留正在运行的任务。所有窗口隐藏且任务结束后，应用按设置退出。

取消音视频转换时，程序会直接通知该任务的 FFmpeg 进程退出，并在清理临时文件后显示“已取消”。PDF 每批最多渲染 4 页，正在执行的原生读取可能需要等到批次结束。Office 自动化和已经开始提交结果的任务需要等待收尾。

## 构建与验证

需要 x64 Windows、支持 .NET 10 的 SDK、Visual Studio C++ x64 工具、Windows SDK 10.0.26100.0 和 PowerShell。打包脚本在本地安装 WiX 5.0.2。首次还原需要访问 NuGet。

```powershell
dotnet build FileConverter.sln -c Release
dotnet run --project tests -c Release
./Installer/Pack.ps1 -Edition Full
./Installer/Pack.ps1 -Edition Lite
./tests/Shell.cmd
powershell.exe -NoProfile -File tests/Window.ps1 -Exe (Resolve-Path Installer/bin/appFull/FileConverter.exe).Path
```

运行 `tests/Cancel.ps1` 可在隔离配置中自动生成约 829 MB 的临时视频，测试取消响应并检查源文件。若旧程序正在使用默认构建目录，可用 `./Installer/Pack.ps1 -PayloadName app-018` 单独打包，窗口测试对应传入 `-Exe (Resolve-Path Installer/bin/app-018Full/FileConverter.exe).Path`。

使用默认路径构建两版后，运行 `powershell.exe -NoProfile -File tests/Runtime.ps1 -Base "$pwd\Installer\bin\app"` 检查运行时来源及缺失提示。两版各自保留完整的 WinRT 和 WinUI 投影，不跨版本复制裁剪后的组件。

在干净测试账户运行 `powershell.exe -NoProfile -File tests/Install.ps1 -Edition Lite -SwitchEdition -TestMenu` 会通过 EXE 实际安装并卸载应用。正式发行仅使用 [分阶段签名与验收流程](SIGNING.md)。本地打包仅用于开发验证。

## 源码

- src/Core 保留 C# 转换作业、预设及 XML 迁移逻辑，Queue.cs 负责并发和任务状态。
- src/App 使用 WinUI 3 实现主页、任务、预设、设置、关于、统一进度与托盘。
- src/Shell 是 C++ 资源管理器扩展。安装清单和独立应用身份在 Installer 下。
- tests 包含转换检查、原版对照入口、COM 宿主、真实窗口和安装测试。

## Thanks

Thanks to all the contributors of File Converter project.

### Localization

* Thanks to **Khidreal** and **hugok79** for the Portuguese localization.
* Thanks to **Marhc** for the Brazilian localization.
* Thanks to **Chachak** for the Spanish localization.
* Thanks to **Davide** for the Italian localization.
* Thanks to **nikotschierske** for the German localization.
* Thanks to **Snoopy1866** for the Simplified Chinese localization.
* Thanks to **MayaC0re** for the Turkish localization.
* Thanks to **vishveshjain** for the Hindi localization.
* Thanks to **Mahmoud0Sultan** for the Arabic localization.
* Thanks to **Sedimentary-Rock**, **NeKoOuO** and **PeterDaveHello** for the Traditional Chinese localization.
* Thanks to **CrisBalGreece** for the Greek localization.
* Thanks to **AshiVered** for the Hebrew localization.
* Thanks to **MrHero118** and **Mehrdad32** for the Persian localization.
* Thanks to **crnobog69** for the Serbian localizations.
* Thanks to **oogamiyuta** for the Japanese localization.
* Thanks to **AidyTheWeird** for the Czech localization.
* Thanks to **Alanimdeo** for the Korean localization.
* Thanks to **vrykolakas166** and **thaovd** for the Vietnamese localization.
* Thanks to **iliamak** for the Russian localization.
* Thanks to **itsmefdil** for the Indonesian localization.
* Thanks to **hamzaharoon1314** for the Urdu localization.
* Thanks to **Zyvrec7** and **stohlferenc** for the Hungarian localization.
* Thanks to **Maerek** and **MrPrince419** for the Polish localization.
* Thanks to **rkalitta** for the Swedish localization.

## Middlewares

File converter uses the following middlewares:

**ffmpeg** (v8.0.1) as file conversion software.
Thanks to ffmpeg devs for this awesome open source file conversion tool. [Web site link](https://ffmpeg.org)

**Magick.NET** (14.17.2) as image edition and conversion software.
Thanks to image magick devs for this awesome open source image edition software suite.  [Web site link](http://imagemagick.net)
And thanks to dlemstra for the C# wrapper of this software. [Github link](https://github.com/ImageMagick/ImageMagick)

**Ghostscript** (10.02.1) as pdf edition software.
Thanks to ghostscript devs. [Download link](https://www.ghostscript.com/download/gsdnld.html)

**Ripper** and **yeti.mmedia** for CD Audio extraction.
Thanks to Idael Cardoso for his work on CD Audio ripper. [Code project link](https://www.codeproject.com/Articles/5458/C-Sharp-Ripper)

## License

File Converter is licensed under the GPL version 3 License.
For more information check the LICENSE.md file in your installation folder or the [gnu website](https://www.gnu.org/licenses/gpl.html).

## 应用图标

应用标题栏、关于弹窗和安装器横幅共用 src/App/Logo.svg。安装器使用 Installer/LogoArt.cs 绘制该图中的圆角渐变矩形和折线，新增图形类型时须同步更新绘制代码。修改图标后，在仓库根目录运行 Windows PowerShell 命令 powershell.exe -NoProfile -File Installer/Icon.ps1 重新生成 Windows 所需的 App.ico 与身份包 Logo.png，再发布两个版本。
