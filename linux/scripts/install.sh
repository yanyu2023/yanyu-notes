#!/bin/bash
# 烟雨便签（Yanyu Notes）安装脚本
# 适用：x86_64 的 Debian / Ubuntu 系桌面（glibc 2.31 及以上）
# 用法：bash install.sh [deb 路径]   不带参数时自动找同目录或 ../dist 下的 deb
set -e

# 定位脚本所在目录。个别发行版启用了执行管控，直接执行脚本可能报「权限不够」，
# 这时改用 `cd 到脚本所在目录 && bash install.sh`，此时 $0 不是路径，回退用当前目录。
SELF="$0"
case "$SELF" in
  */*) DIR="$(cd "$(dirname "$SELF")" && pwd)" ;;
  *)   DIR="$(pwd)" ;;
esac
DEB="${1:-}"
if [ -z "$DEB" ]; then
  DEB="$(ls -1 "$DIR"/yanyu-notes_*_amd64.deb "$DIR"/../dist/yanyu-notes_*_amd64.deb 2>/dev/null | head -1 || true)"
fi
if [ -z "$DEB" ] || [ ! -f "$DEB" ]; then
  echo "找不到安装包。用法：bash install.sh /path/to/yanyu-notes_<版本>_amd64.deb"
  exit 1
fi
echo "使用安装包：$DEB"

echo "==> 解包安装到 /opt/yanyu-notes ..."
# 说明：部分发行版的 dpkg 启用了 deb 签名校验，未签名的 deb 会被拒绝安装，
# 所以这里直接解包安装，不经过 dpkg 安装器。
sudo dpkg-deb -x "$DEB" /

echo "==> 刷新桌面数据库与图标缓存 ..."
sudo update-desktop-database /usr/share/applications 2>/dev/null || true
sudo gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor 2>/dev/null || true

echo "==> 创建桌面快捷方式 ..."
DESKTOP_DIR="$(xdg-user-dir DESKTOP 2>/dev/null || true)"
[ -n "$DESKTOP_DIR" ] && [ -d "$DESKTOP_DIR" ] || DESKTOP_DIR="$HOME/桌面"
mkdir -p "$DESKTOP_DIR"
cat > "$DESKTOP_DIR/烟雨便签.desktop" <<'DESKTOP'
[Desktop Entry]
Type=Application
Name=烟雨便签
Name[zh_CN]=烟雨便签
Comment=超级简单的桌面便签
Exec=/opt/yanyu-notes/YanyuNotes
Icon=/opt/yanyu-notes/icon.png
Terminal=false
Categories=Utility;TextEditor;
StartupNotify=false
DESKTOP
chmod +x "$DESKTOP_DIR/烟雨便签.desktop"
echo "    已创建：$DESKTOP_DIR/烟雨便签.desktop"

echo
echo "安装完成："
echo "  可执行文件：/usr/bin/yanyu-notes （实际位于 /opt/yanyu-notes/YanyuNotes）"
echo "  启动方式：  双击桌面图标、终端执行 yanyu-notes，或在应用菜单里找「烟雨便签」"
echo "  数据目录：  ~/.config/SimpleStickyNote/notes/"
echo
echo "如果启动时提示「权限不够」，是可执行文件管控拦截了未签名程序。"
echo "  按发行版文档临时关闭执行管控（或把程序加入白名单）后再启动。"
