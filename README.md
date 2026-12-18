# 烟雨便签 · Yanyu Notes

<p align="center">
  <img src="assets/icon.png" width="110" alt="烟雨便签">
</p>

<p align="center">超级简单的桌面便签。Windows 上是一个 exe 直接双击；Linux（x86_64，Debian / Ubuntu 系）用 deb 安装。两边数据格式完全一样，便签可以互相拷。</p>

<p align="center">
  <img src="windows/screenshot.png" width="420" alt="烟雨便签界面">
</p>

## 两个平台

| | Windows 版 | Linux 版 |
|---|---|---|
| 版本 | 1.0.1 | 1.0.4 |
| 技术栈 | C# + WinForms（.NET Framework 4.x，系统自带） | C# + Avalonia 11（.NET 8，deb 自包含） |
| 怎么拿到 | [Releases](https://github.com/yanyu2023/yanyu-notes/releases/latest) 下载 `yanyu-notes.zip`，解压双击 `烟雨便签.exe` | [Releases](https://github.com/yanyu2023/yanyu-notes/releases/latest) 下载 `yanyu-notes-linux-amd64.deb`，用 `linux/scripts/install.sh` 或 `sudo dpkg-deb -x` 安装 |
| 源码 | [windows/](windows/) | [linux/](linux/) |
| 数据目录 | `%APPDATA%\SimpleStickyNote\notes\` | `~/.config/SimpleStickyNote/notes/` |
| 开机自启 | 注册表 Run 项 | `~/.config/autostart/yanyu-notes.desktop` |

Windows 版免安装、不联网、单个 exe 约 110 KB；第一次运行如果弹「Windows 已保护你的电脑」（程序没有数字签名证书），点「更多信息」→「仍要运行」。

Windows 安装包直链（每次发新版都指向最新）：`https://github.com/yanyu2023/yanyu-notes/releases/latest/download/yanyu-notes.zip`

Linux 安装包直链：`https://github.com/yanyu2023/yanyu-notes/releases/latest/download/yanyu-notes-linux-amd64.deb`

## 功能

| 操作 | 说明 |
|---|---|
| 自动保存 | 直接打字，停 0.7 秒自动保存；`Ctrl + S` 立即保存 |
| 移动 / 缩放 | 拖顶部空白处移动；拖四条边或四个角缩放 |
| 右上角按钮 | 列表、颜色、置顶（打开后变蓝并显示「已置顶」）、最小化、收起（收进托盘） |
| 右键菜单 | 剪切 / 复制 / 粘贴 / 换色 / 置顶 / 字号 / 开机自动启动 / 新建便签 / 清空 / 删除这张便签 / 隐藏 / 退出 |
| 快捷键 | `Ctrl + S` 立即保存，`Ctrl + N` 新建一张，`Ctrl + 滚轮` 调字号 |
| 多张便签 | 可以同时开很多张，每张各自记住文字、颜色、位置和大小 |
| 项目符号 / 待办 | 点「列表」选符号；`☐` 点一下变 `☑`，该行文字变浅并加删除线；回车自动续行，数字自动递增 |
| 托盘 | 双击托盘图标显示全部便签；右键可新建 / 显示全部 / 隐藏全部 / 开机自动启动 / 退出 |
| 收起不是退出 | 点「收起」只是藏到托盘，文字还在；只有「退出便签」才真正结束进程 |

Linux 版另外多了**圆圈待办**（`◯` / `◉`），并且待办标记是程序自己绘制的矢量图形，不依赖系统字体里有没有这些字符。

## 数据存在哪 / 两个平台之间搬

每张便签一个文件夹，里面两个文件：

- `note.txt`：便签文字（UTF-8 无 BOM）
- `state.ini`：位置、大小、颜色、字号、是否置顶、当前项目符号

把 Windows 的 `%APPDATA%\SimpleStickyNote\notes\` 整个目录拷到 Linux 的 `~/.config/SimpleStickyNote/notes/`，文字、颜色、字号、置顶、列表符号都会带过来（窗口坐标是按各自系统的像素记录的，位置可能要手动挪一下）。

想换数据目录：设置环境变量 `STICKY_DATA`。

## 自己编译

- Windows：`windows/build.cmd`，用系统自带的 `csc.exe`（.NET Framework 4.x），产物 `烟雨便签.exe`
- Linux：`linux/scripts/build-deb.sh`，需要 .NET 8 SDK 和 `dpkg-deb`，产物 `dist/yanyu-notes_<版本号>_amd64.deb`

编译、安装与排错的细节分别见 [windows/README.md](windows/README.md)、[linux/README.md](linux/README.md) 和 [linux/docs/deploy.md](linux/docs/deploy.md)。

## 已知事项

- Linux 版面向 x86_64、glibc 2.31 及以上的 Debian / Ubuntu 系桌面系统，deb 为自包含发布，目标机不需要装 .NET。
- **部分国产化发行版默认开启可执行文件管控**，未签名程序会被拒绝运行（提示「权限不够」），开关命令因发行版而异，按系统文档临时放行即可；**部分发行版的 dpkg 还启用了 deb 签名校验**，会拒绝安装未签名包，这种情况下用 `dpkg-deb -x` 解包安装绕过。
- 部分系统自带的中文字体缺 `☐ ☑ ◯ ◉` 字形，所以 Linux 版这些标记由程序自己绘制。
- Linux 版桌面快捷方式的图标写绝对路径 `/opt/yanyu-notes/icon.png`，因为按图标主题名查找在部分机器上会显示成齿轮。

## 许可

MIT，见 [LICENSE](LICENSE)。
