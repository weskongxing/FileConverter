# File Converter 开发交接

## 新会话可直接粘贴

> 请用中文维护 weskongxing/FileConverter。先读 AGENTS.md、HANDOFF.zh-CN.md 和 DEVELOPMENT.zh-CN.md，检查工作区、远端 integration 和最新 CI。以远端已验证提交为基准，保留本地改动。当前目标为 1.0.0，未经确认不要改版本、公开发布、上传测试包或在主力桌面安装。签名与发布按 SIGNING.md 单独核实。我的本轮任务是 ______。

## 获取源码与确认状态

新电脑可运行 `git clone --branch integration https://github.com/weskongxing/FileConverter.git`。已有仓库先从根目录执行以下检查。fork 的 gh 默认目标可能是上游，务必指定仓库。不要对旧本地分支强推或直接重置。

```powershell
git status -sb
git branch -vv
git log -3 --oneline
git diff --stat
git diff --cached --stat
git ls-remote origin refs/heads/integration refs/tags/v1.0.0
$repo = 'weskongxing/FileConverter'
gh repo view $repo --json nameWithOwner,defaultBranchRef
gh run list -R $repo --branch integration --limit 3 --json headSha,conclusion,status,url
```

若本地与远端不同，先确认 origin 指向上述 fork，再执行 `git fetch origin integration` 和 `git log --left-right --oneline HEAD...FETCH_HEAD`。只迁移已检查的源码差异，勿将旧交接记录、个人配置或历史分支整体推送。新检出按[开发手册](DEVELOPMENT.zh-CN.md)恢复依赖。

## 1.0.0 交接基线

- 产品版本 1.0.0 见 version.xml 和 src/App/App.csproj。内部 MSI 1.3.0、身份包 1.3.0.0 用于升级旧开发版。保留 GPL v3、原作者和第三方许可。后续变更遵循 AGENTS.md 和当次版本要求。
- 已补齐配置写入回滚、启动时菜单修复、测试管道隔离、安装组件校验、签名身份共用和分步发布。测试边界见[验收记录](VALIDATION.zh-CN.md)。CI 状态须按实际提交重新核对。
- 正式签名及发布仍需外部批准。先向维护者确认审批进度，不重复申请。未批准时只运行 checks，保持草稿状态。任何公开说明都不要包含邮件、申请表、草稿标识、凭据、个人路径或真实转换记录。
- 审核后按[签名流程](SIGNING.md)复核批准主体、权限、发布提交和空草稿。发布者取自 Installer/Identity/AppxManifest.xml。须在隔离环境验证旧开发身份清理、正式注册、安装和卸载。禁止为方便测试将开发证书加入信任库。
- 真实发布分两次手动触发，先签名并上传草稿，再验收草稿内的原件。只有测试通过且获授权后才可提交校验文件摘要公开发布。附件上传中断时先核对远端已有附件与哈希，勿重复签名或覆盖。

每轮交接只记录可公开的技术变更、测试范围和剩余阻塞。生产变量、批准信息及审核通信保留在受控环境中。
