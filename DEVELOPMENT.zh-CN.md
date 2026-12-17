# File Converter 开发手册

先读 [会话交接](HANDOFF.zh-CN.md)，再按任务选下列步骤。产品行为见 [README](README.md)，历史测试边界见 [验收记录](VALIDATION.zh-CN.md)，签名接入见 [SIGNING.md](SIGNING.md)。

## 从干净源码开始

Windows x64，PowerShell 7，.NET 10 SDK，Visual Studio 的 MSVC x64 工具，Windows SDK 10.0.26100.0，系统 .NET Framework 4.x。打包脚本使用 vswhere、x64 SDK、Framework64 csc 和本地 WiX 5.0.2。Windows PowerShell 5.1 用于 UI Automation 和部分安装器检查。首次需要 NuGet 和 GitHub 网络访问。

```powershell
$ErrorActionPreference = 'Stop'
dotnet --list-sdks
./Installer/RestoreMiddleware.ps1
dotnet run --project tests/Checks.csproj -c Release
if ($LASTEXITCODE) { throw 'Core regression failed' }
```

恢复脚本校验 5 个固定 SHA-256，已有文件不匹配时先查来源，不要直接更新哈希。源码树不提交下载依赖、Installer/bin、obj、artifacts、证书或安装日志。测试入口 tests/Program.cs 默认自建样本，覆盖设置往返、格式分组、输出路径、防重名、队列和取消、失败保留源文件、17 种格式。实际 Office 自动化需单独准备 Office 与测试材料。

### 复现 CI 的未签名构建

在独立干净检出中执行。三个阶段复用工作目录，按顺序串行运行，整个过程不安装。已有开发签名的输出目录可能带 DeveloperIdentity，不要用于正式打包。

```powershell
./tests/ReleaseChecks.ps1
pwsh -NoProfile -File tests/DraftSimulation.ps1
if ($LASTEXITCODE) { throw 'Draft simulation failed' }
. ./Installer/StageFiles.ps1
foreach ($stage in 'Components','Msi','Setup') {
    foreach ($edition in 'Full','Lite') {
        ./Installer/Pack.ps1 -Stage $stage -Edition $edition
    }
    Assert-StageFiles $stage "Installer/bin/$stage"
}
$version = ([xml](Get-Content version.xml -Raw)).Version.Latest.Display
foreach ($edition in 'Full','Lite') {
    $exe = (Resolve-Path "Installer/bin/Setup/$edition/FileConverter-$version-$edition-Setup-x64.exe").Path
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/InstallerDesktop.ps1 -Exe $exe -StageRoot Installer/bin
    if ($LASTEXITCODE) { throw "Installer check failed for $edition" }
}
```

| 路径或模式 | 用途 |
|---|---|
| Installer/bin/appFull、appLite | 运行目录。两版均从根启动器进入 App/FileConverter.App.exe，Lite 检查系统运行时，Full 自带运行时 |
| Installer/bin/Components、Msi、Setup | 分阶段交付目录，分别含 Full 和 Lite。各阶段之间的签名仅由正式工作流执行 |
| Installer/bin/signed-* | SignPath 返回的文件，VerifyStage.ps1 校验后复制到下一阶段输入 |
| dist | 生产工作流最终附件。普通检查不生成受信任发行包 |
| Pack.ps1 默认 Local | 仅构建未签名开发包和 DeveloperIdentity 清单，不创建密钥。自签名测试包仅由独立 Actions 工作流生成 |

### 发布目录与语言

每次新构建使用干净的输出目录或指定不同的 `-PayloadName`，三个阶段使用同一名称。对默认目录运行 `./tests/Layout.ps1`，自定义名称传 `-Base Installer/bin/app-数字`。两版入口相同，实际窗口进程在 App 子目录，扩展外部位置也为 App。Core 卫星程序集通过 LanguageResources.cs 从 Languages 加载。保留源项目所有翻译，仅筛选发布产物。WinUI 的原生 MUI 必须能在 XAML 模块旁按区域名查找。构建树为中英文创建固定硬链接，MSI 解包后可能成为独立文件。新增应用翻译无需再扩展这两个原生路径。不要裁剪或拆分 WinUI PRI 索引。

## 按现象找代码

| 要改什么 | 首先检查 | 保持的行为 |
|---|---|---|
| 多次启动与文件导入 | src/App/App.xaml.cs 的 ReadRequest、OnLaunched、Listen、Handle、OpenMain | 同会话互斥锁和命名管道转发，请求去重，主实例处理后确认。启动器退出不代表 Lite 主进程退出 |
| 文件分组、参数、预设 | src/App/App.xaml.cs、Options.cs、Preferences.cs，src/Core/Catalog.cs、ConversionPreset | 组操作与单文件操作分离。主页空路径输出到原目录，Explorer 保留预设模板 |
| 外观、语言、配置 | src/App/Appearance.cs、Preferences.cs，src/Core/Settings.cs、SettingsService.Migration.cs、Settings.default.xml | 保留中英文、深浅模式及材质降级。旧配置要测迁移与重读 |
| 任务取消、并发 | src/Core/Queue.cs、ConversionJobs，src/App/Progress.cs | Work 复制预设，TaskCenter 管并发，光盘串行，Office 走 STA。避免在 UI 线程阻塞等待编码器退出 |
| 后台和历史 | src/App/Tray.cs、Progress.cs | 多批次共享进度窗口，完成记录独立于运行队列。删除历史不删文件 |
| 右键菜单 | src/Shell/Shell.cpp、src/Core/Catalog.cs、src/App/Identity.cs | 现代菜单由 Explorer 布局，经典菜单仍可用。精简模式最多 12 个预设，另有配置入口和超量时的更多入口 |
| 安装与升级 | Installer/Setup.cs、Product.wxs、Worker.cs、LiteLauncher.cs、Identity/AppxManifest.xml | EXE 引导 MSI，区分用户与全局范围。取消、修复、跨范围升级分别测试 |

### 数据与进程边界

- 默认数据目录 `%LOCALAPPDATA%\weskongxing\FileConverter`。Settings.user.xml 保存配置，menu.tsv 是 UTF-16 菜单索引，History.json 含用户文件路径，UI-errors.log 记录部分异常。排障分享前脱敏。
- App 启动可用 `--settings`、`--presets`、`--conversion-preset "To Jpg"`。长文件列表经 Requests 目录与 `--input-files` 传递。不要用有删除源文件动作的个人预设测试。
- Apply 和 ApplyCompact 先准备 XML 和菜单索引，再替换索引，最后提交 XML。失败时尝试恢复索引和图标标记。断电时不保证跨文件原子性。下次启动按 XML 重建菜单，写入失败仍保留已读设置。排查残留备份时勿直接删除用户文件。
- FC_TEST_HOME 重定向测试数据，互斥锁与管道按会话及标准化测试目录的 SHA-256 隔离。相同目录仍共用实例。涉及鼠标与焦点的测试应串行。真实 Explorer 不一定继承此变量，菜单可见性与隔离配置下的项目数须分别验证。

## 测试分层

1. 普通开发先跑核心回归和上面的安装属性检查。ReleaseChecks.ps1 检查缺件、空文件、多件、签名策略和草稿身份。DraftSimulation.ps1 使用本地模拟接口，须在独立 pwsh 进程执行。InstallerDesktop.ps1 指定 -StageRoot 时用 WiX 解包比对 MSI 和组件哈希，正式流程加 -Signed 选择签名阶段产物。脚本只读提取 EXE 内嵌 MSI 并检查版本、MSIRESTARTMANAGERCONTROL=Disable、REBOOT=ReallySuppress。它不能证明真实升级不会影响桌面。
2. 交互式测试会打开窗口和改变焦点。使用测试账户，按需运行。每次都检查返回码和断言。例子使用上面生成的 Full。

```powershell
$app = (Resolve-Path Installer/bin/appFull/FileConverter.exe).Path
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/Compact.ps1 -Exe $app
if ($LASTEXITCODE) { throw 'Compact menu failed' }
```

3. 专项用例见 tests/Pages.ps1（页面）、TrayMenu.ps1（间距）、Background.ps1（后台）、Cancel.ps1（大文件，需额外磁盘空间）、SetupRecovery.ps1（模拟 1618 与取消）。参数以各脚本 param 声明为准，运行前确认测试实例已退出。
4. 仅在隔离 Windows 11 环境验证安装、升级和卸载。先做虚拟机快照。tests/Install.ps1 需要干净账户，勿绕过已有安装检测。装好扩展后，用 tests/ShellLifetime.ps1 验证进程身份和 COM 激活，两版均传根目录 FileConverter.exe。tests/Focus.ps1 传 FileConverter.exe 并加 `-Cycles 6 -RequireRegisteredMenu`，会移动鼠标并右键测试文件。未要求真实菜单时探针 10 也可能放行。

## 已知回归的判断依据

- **右键后应用退出**。旧进程曾以代码 1 退出且无常规崩溃事件。检查 AppModel-Runtime/Admin 与 ShellLifetime，主程序必须保持 unpackaged，勿把 msix 声明加回 src/App/app.manifest。设置页检查用户扩展的包身份和外部路径，不能用 Package.Current 判断。
- **安装后桌面失去响应**。先查 `%TEMP%\FileConverter-*.log` 与 Application 中 RestartManager 的事件，再分别验证 Shell_TrayWnd、桌面窗口响应及所属 PID。不能只看进程存在或安装返回 0。不要复用旧 PID、无差别结束 Explorer 或在主机覆盖安装验证。历史修复见 VALIDATION.zh-CN.md 的 1.2.9。
- **安装失败**。1618 查同时间的 MsiInstaller 事务，先等待，勿终止其他安装。3010 表示需要用户择时重启。菜单缺失查 FileConverter-Registration.log 和当前用户注册包。安装成功与扩展注册成功分别验收。
- **签名或发布中断**。先核对 fork、草稿 ID、完整 SHA、签名请求状态和附件。不要重跑已审批阶段或删除部分上传，直到确认可恢复路径。
