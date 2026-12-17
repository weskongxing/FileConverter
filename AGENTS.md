# File Converter 版本管理

[新会话交接](HANDOFF.zh-CN.md) · [开发与测试手册](DEVELOPMENT.zh-CN.md)

按独立项目维护，首版 0.1.0。除非用户指定版本，每轮功能或修复完成后增加 0.0.1，同一轮调试不重复递增。按用户指定的进位示例 0.0.10 → 1.1.0 处理。同步 version.xml、变更日志、src/App/App.csproj、Installer/Product.wxs 和 Installer/Identity/AppxManifest.xml，身份版本补第四位 0。保留上游许可和署名。

## 资源管理器右键菜单

Windows 11 使用原生现代菜单，直接平铺所有适用预设。由 Explorer 管理菜单布局和滚动，不添加自定义弹出菜单、独立预设窗口或人为分级。保留经典菜单兼容性。
