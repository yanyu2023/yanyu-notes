using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace SimpleSticky
{
    /// <summary>
    /// 程序上下文：数据目录、多张便签、托盘图标、开机自启。
    /// 对应 Windows 版的 NoteAppContext。
    /// </summary>
    internal sealed class NoteApp
    {
        private const string AutoStartFileName = "yanyu-notes.desktop";

        private readonly string dataDir;
        private readonly string notesDir;
        private readonly List<NoteWindow> notes = new List<NoteWindow>();
        private readonly IClassicDesktopStyleApplicationLifetime desktop;

        private TrayIcon tray;
        private NativeMenu trayMenu;
        private NativeMenuItem autoStartItem;
        private bool exiting;
        private NoteWindow lastActive;
        private DateTime lastTrayClick = DateTime.MinValue;

        internal static WindowIcon AppIcon { get; private set; }

        internal NoteApp(IClassicDesktopStyleApplicationLifetime desktop)
        {
            this.desktop = desktop;

            dataDir = NoteStore.ResolveDataDir();
            notesDir = Path.Combine(dataDir, "notes");
            Directory.CreateDirectory(notesDir);
            NoteStore.MigrateLegacyNote(dataDir, notesDir);

            AppIcon = LoadIcon();
            BuildTray();
            LoadNotes();

            SingleInstance.StartServer(() =>
            {
                Dispatcher.UIThread.Post(() => CreateNote(lastActive));
            });
        }

        private static WindowIcon LoadIcon()
        {
            try
            {
                using (Stream stream = AssetLoader.Open(new Uri("avares://YanyuNotes/Assets/icon.png")))
                {
                    return new WindowIcon(new Bitmap(stream));
                }
            }
            catch
            {
                return null;
            }
        }

        // ---------- 托盘 ----------

        private void BuildTray()
        {
            trayMenu = new NativeMenu();

            NativeMenuItem newItem = new NativeMenuItem("新建便签");
            newItem.Click += delegate { CreateNote(lastActive); };
            trayMenu.Add(newItem);

            NativeMenuItem showAll = new NativeMenuItem("显示全部便签");
            showAll.Click += delegate { ShowAllNotes(); };
            trayMenu.Add(showAll);

            NativeMenuItem hideAll = new NativeMenuItem("隐藏全部便签");
            hideAll.Click += delegate { HideAllNotes(); };
            trayMenu.Add(hideAll);

            trayMenu.Add(new NativeMenuItemSeparator());

            autoStartItem = new NativeMenuItem("开机自动启动");
            autoStartItem.ToggleType = NativeMenuItemToggleType.CheckBox;
            autoStartItem.Click += delegate { ToggleAutoStart(); };
            trayMenu.Add(autoStartItem);

            trayMenu.Add(new NativeMenuItemSeparator());

            NativeMenuItem exit = new NativeMenuItem("退出便签");
            exit.Click += delegate { ExitApp(); };
            trayMenu.Add(exit);
            RefreshTrayState();

            tray = new TrayIcon
            {
                Icon = AppIcon,
                ToolTipText = "烟雨便签（双击显示全部）",
                Menu = trayMenu,
                IsVisible = true
            };

            tray.Clicked += delegate
            {
                DateTime now = DateTime.Now;
                if ((now - lastTrayClick).TotalMilliseconds < 500)
                {
                    ShowAllNotes();
                    lastTrayClick = DateTime.MinValue;
                }
                else
                {
                    lastTrayClick = now;
                }
            };
        }

        private void RefreshTrayState()
        {
            if (autoStartItem != null)
            {
                autoStartItem.IsChecked = IsAutoStartEnabled();
            }
        }

        // ---------- 便签管理 ----------

        private void LoadNotes()
        {
            List<string> dirs = new List<string>(Directory.GetDirectories(notesDir));
            dirs.Sort(StringComparer.OrdinalIgnoreCase);

            foreach (string dir in dirs)
            {
                bool hasFiles = File.Exists(Path.Combine(dir, "note.txt")) ||
                                File.Exists(Path.Combine(dir, "state.ini"));
                if (!hasFiles)
                {
                    continue;
                }

                try
                {
                    AttachWindow(dir, null);
                }
                catch
                {
                }
            }

            if (notes.Count == 0)
            {
                string dir = NoteStore.NewNoteDir(notesDir);
                try
                {
                    Directory.CreateDirectory(dir);
                    NoteStore.WriteNoteText(Path.Combine(dir, "note.txt"), NoteWindow.WelcomeText);
                }
                catch
                {
                }
                AttachWindow(dir, null);
            }

            foreach (NoteWindow window in notes.ToArray())
            {
                window.Show();
            }

            if (notes.Count > 0)
            {
                NoteWindow last = notes[notes.Count - 1];
                last.Activate();
                last.FocusEditor();
            }
        }

        private NoteWindow AttachWindow(string dir, PixelPoint? startAt)
        {
            NoteWindow window = new NoteWindow(this, dir, startAt);
            window.Closed += delegate { NoteWindowClosed(window); };
            window.Activated += delegate { lastActive = window; };
            notes.Add(window);
            return window;
        }

        private void NoteWindowClosed(NoteWindow window)
        {
            notes.Remove(window);
            if (lastActive == window)
            {
                lastActive = null;
            }

            if (exiting)
            {
                return;
            }

            if (notes.Count == 0)
            {
                CreateNote(null);
            }
        }

        internal NoteWindow CreateNote(NoteWindow near)
        {
            if (exiting)
            {
                return null;
            }

            string dir = NoteStore.NewNoteDir(notesDir);
            try
            {
                Directory.CreateDirectory(dir);
                NoteStore.WriteNoteText(Path.Combine(dir, "note.txt"), "");
            }
            catch
            {
            }

            PixelPoint? startAt = null;
            if (near != null && near.IsVisible && near.WindowState == WindowState.Normal)
            {
                double offset = near.ScaleValue(30);
                startAt = new PixelPoint(near.Position.X + (int)offset, near.Position.Y + (int)offset);
            }

            NoteWindow window = AttachWindow(dir, startAt);
            window.ShowNote();
            return window;
        }

        internal async void DeleteNote(NoteWindow window)
        {
            if (window == null)
            {
                return;
            }

            bool ok = await Dialogs.Confirm(window, "确定删除这张便签吗？文字会一起删除。", "烟雨便签");
            if (!ok)
            {
                return;
            }

            string dir = window.NoteDirectory;
            window.CloseForGood();
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch
            {
            }
        }

        internal void ShowAllNotes()
        {
            if (notes.Count == 0)
            {
                CreateNote(null);
                return;
            }

            foreach (NoteWindow window in notes.ToArray())
            {
                window.ShowNote();
            }

            NoteWindow target = lastActive != null && notes.Contains(lastActive)
                ? lastActive
                : notes[notes.Count - 1];
            target.Activate();
            target.FocusEditor();
        }

        internal void HideAllNotes()
        {
            foreach (NoteWindow window in notes.ToArray())
            {
                window.HideNote();
            }
            NotifyHidden();
        }

        internal void NotifyHidden()
        {
            // Linux 托盘没有气泡提示，这里保留空实现以保持行为一致。
        }

        internal void ExitApp()
        {
            if (exiting)
            {
                return;
            }

            exiting = true;

            if (tray != null)
            {
                tray.IsVisible = false;
            }

            foreach (NoteWindow window in notes.ToArray())
            {
                window.CloseForGood();
            }

            SingleInstance.Release();

            if (desktop != null)
            {
                desktop.Shutdown();
            }
        }

        // ---------- 开机自启 ----------

        private static string ExecutablePath()
        {
            string path = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(path))
            {
                return path;
            }
            return Path.Combine(AppContext.BaseDirectory, "YanyuNotes");
        }

        private static string AutoStartFilePath()
        {
            string configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrEmpty(configHome))
            {
                configHome = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".config");
            }
            return Path.Combine(configHome, "autostart", AutoStartFileName);
        }

        private static string AutoStartContent()
        {
            // 图标优先用程序目录下的绝对路径，避免某些系统上按图标主题名解析失败而显示成通用图标
            string icon = "yanyu-notes";
            try
            {
                string local = Path.Combine(AppContext.BaseDirectory, "icon.png");
                if (File.Exists(local))
                {
                    icon = local;
                }
            }
            catch
            {
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[Desktop Entry]");
            sb.AppendLine("Type=Application");
            sb.AppendLine("Name=烟雨便签");
            sb.AppendLine("Comment=超级简单的桌面便签");
            sb.AppendLine("Exec=" + ExecutablePath());
            sb.AppendLine("Icon=" + icon);
            sb.AppendLine("Terminal=false");
            sb.AppendLine("X-GNOME-Autostart-enabled=true");
            return sb.ToString();
        }

        internal bool IsAutoStartEnabled()
        {
            try
            {
                string path = AutoStartFilePath();
                if (!File.Exists(path))
                {
                    return false;
                }

                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    if (line.StartsWith("Exec=", StringComparison.OrdinalIgnoreCase))
                    {
                        return string.Equals(line.Substring(5).Trim(), ExecutablePath(), StringComparison.Ordinal);
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        internal void ToggleAutoStart()
        {
            bool enable = !IsAutoStartEnabled();
            try
            {
                string path = AutoStartFilePath();
                if (enable)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, AutoStartContent(), new UTF8Encoding(false));
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }

                if (autoStartItem != null)
                {
                    autoStartItem.IsChecked = enable;
                }
            }
            catch
            {
            }
        }
    }
}
