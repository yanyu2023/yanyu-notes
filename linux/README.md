# 烟雨便签 · Linux 版

超级简单的桌面便签，Linux 移植版（x86_64，Debian / Ubuntu 系，glibc 2.31 及以上）。

> 原版是 Windows 上的 C# WinForms 程序；本目录是它的 **Linux 移植版**：
> 界面层用 Avalonia 11.3 + AvaloniaEdit 重写，业务逻辑与数据格式原样保留。

## 特性

- 多张便签、托盘常驻、开机自启、单实例
- 项目符号 / 编号列表，回车自动续行，回车空项结束列表
- 待办清单两种：方框 `☐/☑`、圆圈 `◯/◉`，点一下勾选，勾选后加删除线
- 待办标记与菜单预览均为**矢量绘制**，不依赖系统字体里有没有这些符号
- 便签颜色、置顶、窗口缩放、右键菜单、剪贴板
- 数据与 Windows 版**完全兼容**：每张便签是 `note.txt` + `state.ini`（CRLF、UTF-8 无 BOM）

## 目录结构

```
src/            Avalonia 工程源码（.NET 8）
  YanyuNotes.csproj
  NoteApp.cs        托盘 / 自启 / 单实例
  NoteWindow.cs     便签窗口（列表续行、待办、菜单）
  NoteHeader.cs     标题栏
  NoteStore.cs      数据读写（与 Windows 版格式一致）
  ListLogic.cs      列表与待办解析
  MarkerPainter.cs / TodoMarkerRenderer.cs / TodoColorizer.cs   待办标记绘制
  Dialogs.cs / SingleInstance.cs / Program.cs / App.axaml(.cs)
  Assets/icon.png
scripts/
  build-deb.sh   构建 + 打包 deb（需要 .NET 8 SDK 和 dpkg-deb）
  install.sh     在目标机上安装（解包 + 刷新缓存 + 建桌面快捷方式）
docs/
  deploy.md   详细部署与排查说明
```

## 构建

```bash
# 需要 .NET 8 SDK
bash scripts/build-deb.sh
# 产物：dist/yanyu-notes_<版本号>_amd64.deb
```

版本号取自 `src/YanyuNotes.csproj` 的 `<Version>`。

## 安装

**方式零：用已打包好的 deb（最省事）**

从 [Releases](https://github.com/yanyu2023/yanyu-notes/releases/latest) 下载 `yanyu-notes-linux-amd64.deb`，然后：

```bash
# 解包安装（不需要 dpkg 安装器，也就绕开了未签名包的校验）
sudo dpkg-deb -x yanyu-notes-linux-amd64.deb /
```

或者把 deb 和 `scripts/install.sh` 放到同一目录，运行它（会顺带建好桌面快捷方式）：

```bash
bash install.sh
```

装完双击桌面图标，或终端执行 `yanyu-notes`。

**方式一：自己构建 deb**

见上面「构建」一节：`bash scripts/build-deb.sh`，产物在 `dist/`，再用 `install.sh` 或 `dpkg-deb -x` 装上。

**方式二：不用 deb，直接跑自包含目录（绿色版）**

```bash
# 需要 .NET 8 SDK 的机器上执行一次
dotnet publish src -c Release -r linux-x64 --self-contained true -o publish
```

把整个 `publish/` 目录拷到目标机任意位置（目标机**不需要**装 .NET），直接运行：

```bash
./publish/YanyuNotes
```

想让它出现在应用菜单里，自己写一个 `/usr/share/applications/yanyu-notes.desktop`：

```ini
[Desktop Entry]
Type=Application
Name=烟雨便签
Exec=/你放的位置/publish/YanyuNotes
Icon=/你放的位置/publish/icon.png
Terminal=false
Categories=Utility;TextEditor;
```

（`icon.png` 在 `src/Assets/icon.png`，拷一份到 publish 目录即可。）

## 已知事项

- **部分国产化发行版默认开启可执行文件管控**，未签名程序会被拒绝运行（提示「权限不够」）。
  开关命令因发行版而异，按系统文档临时放行后再启动；策略不允许改时，只能把程序加入白名单或用厂商签名。
- **桌面快捷方式图标**必须写绝对路径（`Icon=/opt/yanyu-notes/icon.png`）。
  写图标主题名（`Icon=yanyu-notes`）在个别桌面环境上会解析失败、显示成齿轮。
- **部分系统自带的中文字体缺 `☐ ☑ ◯ ◉` 字形**，所以这些标记由程序自己绘制。
- 目标环境为 x86_64、glibc 2.31 及以上；deb 为自包含发布，不需要目标机装 .NET。

## 数据目录

```
~/.config/SimpleStickyNote/notes/
```

Windows 版的便签数据可以直接拷过来复用。
