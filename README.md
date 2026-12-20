# 侧键快启 · SideDock

Windows 小工具。按住一个鼠标侧键，光标旁会展开快捷菜单；点一下 GPT 或 Skydive 即可打开，松开侧键就收起。默认只放这两个入口。

## 开始使用

1. 从 [Releases](https://github.com/q2522879285-source/side-dock/releases/latest) 下载 Windows x64 ZIP，解压后运行 `SideDock.exe`。
2. 右键通知区域的「侧键快启」图标，先试「预览菜单」，再选「绑定后退侧键」或「绑定前进侧键」。默认未绑定；绑定后会接管选中的侧键，不影响另外一个。
3. GPT 优先打开已安装的 ChatGPT，未装时打开网页版。Skydive 需要已安装并完成初始化。公开包只唤起 Skydive，不自动启用麦克风。

## 自己加入口

右键托盘图标，选择「编辑自定义入口」。最多追加四个，每行一个，保存后选择「重新载入设置」：

```ini
action=文档|https://example.com
action=本地应用|C:\Path\App.exe
action=桌面快捷方式|C:\Path\App.lnk
```

支持 HTTPS、本机 EXE 和 Windows 快捷方式。不接受脚本、命令行参数或网络共享执行路径。要恢复原侧键，用「暂停侧键」或退出程序。工具不要求管理员权限、不默认开机自启，不读取剪贴板。

## 可选：把 Skydive 接到自动收音

[给 Codex / Agent 的配置提示词](https://github.com/q2522879285-source/side-dock/blob/main/docs/skydive-agent-prompt.txt)。只有想进一步自动收音时才需要使用，由用户自己确认麦克风和 Windows 授权。这个仓库及下载包不提供提权组件，不会因为安装或打开这份文件而运行任何设置。

## 构建

Windows 10/11 x64，运行 `powershell -NoProfile -File build.ps1`。使用 Windows 上的 .NET Framework 4.x 编译器。应用图标已随源码提供，无需安装 Python；重画图标时才需要 Pillow。

作者：邪恶红猴子。MIT。
