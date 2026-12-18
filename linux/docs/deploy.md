# 烟雨便签 · Linux 版 v1.0.4 部署说明

由 Windows 版（C# + WinForms，.NET Framework 4.x）移植而来。界面层用 **Avalonia 11.3 + AvaloniaEdit** 重写，
业务逻辑与数据格式**完全沿用原版**，Windows 上的便签数据可以直接拷过来用。

---

## 一、交付物

| 文件 | 说明 |
|---|---|
| `yanyu-notes_<版本>_amd64.deb` | 离线安装包（约 29 MB，**自包含**，目标机不需要装 .NET） |
| `install.sh` | 安装脚本（解包安装，不经过 dpkg 安装器） |
| 源码 | 本目录 `src/`，可自行重新编译 |

自己编译出来的包，安装后请自行记录 SHA-256 并核对。

---

## 二、安装（目标机无需联网）

把 deb 和 `install.sh` 拷到目标机同一目录，然后：

```bash
chmod +x install.sh
./install.sh
```

装完就能用了：终端敲 `yanyu-notes`，或在应用菜单里找「烟雨便签」。

或者手动一条命令：

```bash
sudo dpkg-deb -x yanyu-notes_<版本>_amd64.deb / && yanyu-notes
```

> **为什么不用 `dpkg -i`**：部分发行版的 dpkg 加了 deb 签名校验（厂商补丁，通常写在 `/etc/dpkg/dpkg.cfg` 里），
> 未签名的 deb 会被拒绝安装，报「软件包验证失败，拒绝安装」。用 `dpkg-deb -x` 解包不受此限制。

### 依赖

全部是 Debian / Ubuntu 系桌面的常规系统库，一般不需要额外下载：

```
libx11-6 libxext6 libxrender1 libxi6 libxrandr2 libxcursor1
libfontconfig1 libfreetype6 libicu66 libsm6 libice6 libssl1.1 | libssl3
```

（`libicu66` 对应 Ubuntu 20.04 / Debian 11 这一代；更新的系统是 `libicu72` 之类，deb 只作声明用，
实际运行时是自包含的 .NET，装不上依赖也能跑。）

---

## 三、可能遇到的两个拦截

### 1. 可执行文件管控

部分国产化发行版默认开启执行管控，未签名的可执行文件会被拒绝运行（提示「权限不够」，
文件属性里会多出一个安全标记，用 `getfattr` 可以查到）。

```bash
getstatus                        # 查看当前状态（有该命令的系统才有）
sudo setstatus -f exectl off     # 临时关闭执行管控（只影响执行管控，其他保护不动）
sudo setstatus -f exectl warning # 恢复默认
```

> 需要管理员权限。如果目标机不允许改安全策略，就只能走「把程序加入白名单 / 由厂商签名」这条路。

### 2. deb 签名校验

见上面「安装」一节，用 `dpkg-deb -x` 绕过。

---

## 四、数据存在哪 / 从 Windows 迁移

```
~/.config/SimpleStickyNote/notes/
```

每张便签一个文件夹，里面两个文件，**格式与 Windows 版完全一致**：

- `note.txt`：便签文字（UTF-8 无 BOM，CRLF 换行）
- `state.ini`：位置、大小、颜色、字号、是否置顶、当前项目符号

从 Windows 迁移：把 `%APPDATA%\SimpleStickyNote\notes\` 整个目录拷到 Linux 的
`~/.config/SimpleStickyNote/notes/` 即可，文字、颜色、字号、置顶、列表符号都会带过来。
（窗口坐标是按各自系统的像素记录的，位置可能需要手动挪一下。）

想换数据目录：设置环境变量 `STICKY_DATA=/你的/目录`。

开机自启：右键菜单勾选「开机自动启动」，会写 `~/.config/autostart/yanyu-notes.desktop`。

---

## 五、已验证的功能

测试环境：x86_64 桌面（Debian / Ubuntu 系，glibc 2.31）、缩放 1.5。
测试方式：装成 deb 后从 `/opt` 运行，用 xdotool 实际点击 + 截屏 + 读数据文件核对。

- 多张便签：新建（Ctrl+N / 右键 / 托盘）、删除（带确认框）、删最后一张自动补空白便签
- 文字编辑：直接打字、0.7 秒自动保存、Ctrl+S 立即保存、保存状态提示
- 列表符号：16 项菜单（含勾选标记、分隔线）、回车自动续行、数字自动递增、空项回车结束列表
- **待办（方框）**：`☐`/`☑` 点击切换，勾选后删除线 + 文字变浅
- **待办（圆圈）**：`◯`/`◉` 点击切换，勾选后删除线 + 文字变浅；回车续行生成新的未勾选圆圈
- **标记为矢量绘制**：菜单预览与正文标记都正常，无缺字形方块
- 外观：6 种颜色切换、窗口置顶（按钮变「已置顶」蓝底）、圆角、阴影、标题栏日期
- 窗口操作：拖动标题栏移动、拖边缘/角缩放、最小化、收起进托盘、托盘双击恢复
- 右键菜单 16 项：剪切 / 复制 / 粘贴（剪贴板实测通过）/ 换色 / 置顶 / 字号 / 自启 / 新建 / 清空 / 删除 / 隐藏 / 退出
- 快捷键：Ctrl+S、Ctrl+N、Ctrl+滚轮调字号
- 开机自启：开启写 desktop 文件、关闭删除文件
- 单实例：重复运行程序会通知已有实例新建一张便签（锁文件 + Unix 套接字）
- 数据文件格式：CRLF、state.ini 键值与 Windows 版一致

---

## 六、与 Windows 版的差异（少量）

| 项目 | Windows 版 | Linux 版 |
|---|---|---|
| 字体 | 微软雅黑 | Noto Sans CJK SC（系统自带） |
| 托盘提示 | 收起时弹气泡提示 | Linux 托盘没有气泡，改为不提示 |
| 托盘双击 | 原生双击事件 | 500 毫秒内点击两次（Linux 托盘无标准双击事件） |
| 待办方块鼠标手型 | 悬停显示手型光标 | 未实现（点击切换功能正常） |
| 待办种类 | 只有方框 | 方框 + 圆圈（v1.0.2 新增） |
| 开机自启 | 注册表 Run 项 | `~/.config/autostart/yanyu-notes.desktop` |
| 单实例通信 | FindWindow + PostMessage | 锁文件 + Unix 域套接字 |
| 数据目录 | `%APPDATA%\SimpleStickyNote` | `~/.config/SimpleStickyNote` |
| 圆角与阴影 | 系统自带 | 依赖合成器；不支持透明时自动退化为直角无阴影 |

未逐项点击验证的部分：**托盘右键菜单**（托盘图标已确认注册成功、双击恢复已验证，但菜单项没有逐个点过）。

---

## 七、重新编译（需要联网拉 NuGet 包）

```bash
# 需要 .NET 8 SDK
dotnet restore
dotnet build -c Release
dotnet publish -c Release -r linux-x64 --self-contained true -o publish
```

工程里的 `NuGet.config` 指定了国内镜像（`nuget.azure.cn`、`repo.huaweicloud.com`），
如果你在内网，请改成你自己的 NuGet 源。

---

## 八、已知限制

- 只在 x86_64、glibc 2.31 的 Debian / Ubuntu 系桌面上验证过；其他发行版理论兼容，但未逐台实测。
- 基于 rpm 的发行版（CentOS / RHEL 系）不适用这个 deb，需要另外打 rpm。
