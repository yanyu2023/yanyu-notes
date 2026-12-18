#!/bin/bash
# 烟雨便签（Linux 版）构建 + 打包脚本
# 产物：dist/yanyu-notes_<版本号>_amd64.deb
# 依赖：.NET 8 SDK、dpkg-deb（Debian / Ubuntu 系）
set -e

# 定位仓库根目录。个别发行版启用了执行管控，直接执行脚本可能报「权限不够」，
# 这时改用 `cd 到仓库根目录 && bash scripts/build-deb.sh`，此时 $0 不是路径，回退用当前目录。
SELF="$0"
case "$SELF" in
  */*) ROOT="$(cd "$(dirname "$SELF")/.." && pwd)" ;;
  *)   ROOT="$(pwd)" ;;
esac
SRC="$ROOT/src"
RID=linux-x64
PUB="$ROOT/build/publish"

command -v dotnet >/dev/null 2>&1 || { echo "错误：找不到 dotnet，请先安装 .NET 8 SDK"; exit 1; }
command -v dpkg-deb >/dev/null 2>&1 || { echo "错误：找不到 dpkg-deb（需要在 Debian/Ubuntu 系上打包）"; exit 1; }

VER="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$SRC/YanyuNotes.csproj" | head -1)"
[ -n "$VER" ] || { echo "错误：无法从 csproj 读取版本号"; exit 1; }

STAGE="$ROOT/build/yanyu-notes_${VER}_amd64"
OUT="$ROOT/dist/yanyu-notes_${VER}_amd64.deb"

rm -rf "$ROOT/build" "$ROOT/dist"
mkdir -p "$PUB" "$ROOT/dist"

echo "==> 发布 v$VER（$RID，自包含）"
dotnet publish "$SRC" -c Release -r "$RID" --self-contained true \
  -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=true \
  -o "$PUB"

echo "==> 搭建包目录"
mkdir -p "$STAGE/DEBIAN" \
         "$STAGE/opt/yanyu-notes" \
         "$STAGE/usr/bin" \
         "$STAGE/usr/share/applications" \
         "$STAGE/usr/share/icons/hicolor/256x256/apps"

cp -a "$PUB/." "$STAGE/opt/yanyu-notes/"
chmod +x "$STAGE/opt/yanyu-notes/YanyuNotes"
ln -s /opt/yanyu-notes/YanyuNotes "$STAGE/usr/bin/yanyu-notes"
cp "$SRC/Assets/icon.png" "$STAGE/usr/share/icons/hicolor/256x256/apps/yanyu-notes.png"
# 程序目录里也放一份：desktop 文件用绝对路径引用它，不依赖图标主题查找
cp "$SRC/Assets/icon.png" "$STAGE/opt/yanyu-notes/icon.png"

cat > "$STAGE/usr/share/applications/yanyu-notes.desktop" <<'DESKTOP'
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

SIZE_KB=$(du -sk "$STAGE" | cut -f1)

cat > "$STAGE/DEBIAN/control" <<CONTROL
Package: yanyu-notes
Version: $VER
Section: utils
Priority: optional
Architecture: amd64
Depends: libx11-6, libxext6, libxrender1, libxi6, libxrandr2, libxcursor1, libfontconfig1, libfreetype6, libicu66, libsm6, libice6, libssl1.1 | libssl3
Installed-Size: $SIZE_KB
Maintainer: yanyu2023 <yanyu2023@localhost>
Description: 烟雨便签（Yanyu Notes）
 超级简单的 Linux 桌面便签。支持多张便签、项目符号与待办清单、
 托盘常驻、开机自启。
 数据保存在 ~/.config/SimpleStickyNote/notes/，与 Windows 版格式一致。
CONTROL

cat > "$STAGE/DEBIAN/postinst" <<'POST'
#!/bin/sh
set -e
if [ "$1" = "configure" ]; then
  command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database -q /usr/share/applications || true
  command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi
exit 0
POST
chmod 755 "$STAGE/DEBIAN/postinst"

echo "==> 打包"
dpkg-deb --root-owner-group --build "$STAGE" "$OUT"

echo
echo "完成：$OUT"
ls -lh "$OUT"
echo "SHA-256: $(sha256sum "$OUT" | cut -d' ' -f1)"
