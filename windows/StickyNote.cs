using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

using System.Reflection;

[assembly: AssemblyTitle("烟雨便签")]
[assembly: AssemblyProduct("烟雨便签")]
[assembly: AssemblyDescription("超级简单的 Windows 桌面便签")]
[assembly: AssemblyCompany("yanyu2023")]
[assembly: AssemblyFileVersion("1.0.1.0")]
[assembly: AssemblyInformationalVersion("1.0.1")]
[assembly: AssemblyVersion("1.0.1.0")]

namespace SimpleSticky
{
    internal static class Program
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, "SimpleStickyNote-7C1F2B90", out createdNew))
            {
                if (!createdNew)
                {
                    for (int i = 0; i < 40; i++)
                    {
                        IntPtr existing = FindWindow(null, "烟雨便签");
                        if (existing != IntPtr.Zero)
                        {
                            PostMessage(existing, NoteAppContext.WmAppNewNote, IntPtr.Zero, IntPtr.Zero);
                            return;
                        }
                        System.Threading.Thread.Sleep(50);
                    }

                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new NoteAppContext());
            }
        }
    }

    internal sealed class NoteAppContext : ApplicationContext
    {
        internal const int WmAppNewNote = 0x8000 + 1;

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "SimpleStickyNote";

        private readonly string dataDir;
        private readonly string notesDir;
        private readonly List<NoteForm> notes = new List<NoteForm>();
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem autoStartItem;
        private bool exiting;
        private bool hideTipShown;
        private NoteForm lastActive;

        public NoteAppContext()
        {
            dataDir = ResolveDataDir();
            notesDir = Path.Combine(dataDir, "notes");
            Directory.CreateDirectory(notesDir);
            MigrateLegacyNote();

            trayMenu = new ContextMenuStrip();
            trayMenu.ShowImageMargin = false;
            trayMenu.Font = NoteForm.PickFont(9.5f, FontStyle.Regular);

            ToolStripMenuItem newItem = new ToolStripMenuItem("新建便签");
            newItem.Font = new Font(trayMenu.Font, FontStyle.Bold);
            newItem.Click += delegate { CreateNote(lastActive); };
            trayMenu.Items.Add(newItem);
            trayMenu.Items.Add("显示全部便签", null, delegate { ShowAllNotes(); });
            trayMenu.Items.Add("隐藏全部便签", null, delegate { HideAllNotes(); });
            trayMenu.Items.Add(new ToolStripSeparator());

            autoStartItem = new ToolStripMenuItem("开机自动启动");
            autoStartItem.Click += delegate { ToggleAutoStart(); };
            trayMenu.Items.Add(autoStartItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出便签", null, delegate { ExitApp(); });
            trayMenu.Opening += delegate { autoStartItem.Checked = IsAutoStartEnabled(); };

            tray = new NotifyIcon();
            tray.Icon = NoteForm.CreateAppIcon();
            tray.Text = "烟雨便签（双击显示全部）";
            tray.Visible = true;
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { ShowAllNotes(); };

            LoadNotes();
        }

        private static string ResolveDataDir()
        {
            string custom = Environment.GetEnvironmentVariable("STICKY_DATA");
            if (!string.IsNullOrEmpty(custom))
            {
                return custom;
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SimpleStickyNote");
        }

        private void MigrateLegacyNote()
        {
            try
            {
                string legacyNote = Path.Combine(dataDir, "note.txt");
                string legacyState = Path.Combine(dataDir, "state.ini");
                if (!File.Exists(legacyNote) && !File.Exists(legacyState))
                {
                    return;
                }

                if (Directory.GetDirectories(notesDir).Length > 0)
                {
                    return;
                }

                string dir = Path.Combine(notesDir, "note-0001");
                Directory.CreateDirectory(dir);

                if (File.Exists(legacyNote))
                {
                    File.Move(legacyNote, Path.Combine(dir, "note.txt"));
                }
                if (File.Exists(legacyState))
                {
                    File.Move(legacyState, Path.Combine(dir, "state.ini"));
                }
            }
            catch
            {
            }
        }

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
                    AttachForm(dir, null);
                }
                catch
                {
                }
            }

            if (notes.Count == 0)
            {
                string dir = NewNoteDir();
                try
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "note.txt"), NoteForm.WelcomeText, new UTF8Encoding(false));
                }
                catch
                {
                }
                AttachForm(dir, null);
            }

            foreach (NoteForm form in notes.ToArray())
            {
                form.Show();
            }

            if (notes.Count > 0)
            {
                NoteForm last = notes[notes.Count - 1];
                last.Activate();
                last.FocusEditor();
            }
        }

        private NoteForm AttachForm(string dir, Point? startAt)
        {
            NoteForm form = new NoteForm(this, dir, startAt);
            form.FormClosed += NoteFormClosed;
            form.Activated += NoteFormActivated;
            notes.Add(form);
            return form;
        }

        private void NoteFormActivated(object sender, EventArgs e)
        {
            NoteForm form = sender as NoteForm;
            if (form != null)
            {
                lastActive = form;
            }
        }

        private void NoteFormClosed(object sender, FormClosedEventArgs e)
        {
            NoteForm form = sender as NoteForm;
            if (form == null)
            {
                return;
            }

            notes.Remove(form);
            if (lastActive == form)
            {
                lastActive = null;
            }

            if (exiting)
            {
                if (notes.Count == 0)
                {
                    ExitThread();
                }
                return;
            }

            if (e.CloseReason == CloseReason.WindowsShutDown)
            {
                return;
            }

            if (notes.Count == 0)
            {
                CreateNote(null);
            }
        }

        public NoteForm CreateNote(NoteForm near)
        {
            if (exiting)
            {
                return null;
            }

            string dir = NewNoteDir();
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "note.txt"), "", new UTF8Encoding(false));
            }
            catch
            {
            }

            Point? startAt = null;
            if (near != null && near.Visible && near.WindowState == FormWindowState.Normal)
            {
                int offset = near.ScaleValue(30);
                startAt = new Point(near.Bounds.X + offset, near.Bounds.Y + offset);
            }

            NoteForm form = AttachForm(dir, startAt);
            form.ShowNote();
            return form;
        }

        public void DeleteNote(NoteForm form)
        {
            if (form == null)
            {
                return;
            }

            if (MessageBox.Show(form, "确定删除这张便签吗？文字会一起删除。", "烟雨便签",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            string dir = form.NoteDirectory;
            form.CloseForGood();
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

        private string NewNoteDir()
        {
            string baseName = "note-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string dir = Path.Combine(notesDir, baseName);
            int suffix = 2;
            while (Directory.Exists(dir))
            {
                dir = Path.Combine(notesDir, baseName + "-" + suffix);
                suffix++;
            }
            return dir;
        }

        public void ShowAllNotes()
        {
            if (notes.Count == 0)
            {
                CreateNote(null);
                return;
            }

            foreach (NoteForm form in notes.ToArray())
            {
                form.ShowNote();
            }

            NoteForm target = lastActive != null && notes.Contains(lastActive)
                ? lastActive
                : notes[notes.Count - 1];
            target.Activate();
            target.FocusEditor();
        }

        public void HideAllNotes()
        {
            foreach (NoteForm form in notes.ToArray())
            {
                form.HideNote();
            }
            NotifyHidden();
        }

        public void NotifyHidden()
        {
            if (hideTipShown)
            {
                return;
            }

            hideTipShown = true;
            ShowTrayTip("烟雨便签已收进托盘，双击托盘图标就能重新打开。", 2500);
        }

        private void ShowTrayTip(string text, int timeout)
        {
            try
            {
                if (tray != null)
                {
                    tray.ShowBalloonTip(timeout, "烟雨便签", text, ToolTipIcon.Info);
                }
            }
            catch
            {
            }
        }

        public void ExitApp()
        {
            if (exiting)
            {
                return;
            }

            exiting = true;
            if (tray != null)
            {
                tray.Visible = false;
            }

            foreach (NoteForm form in notes.ToArray())
            {
                form.CloseForGood();
            }

            ExitThread();
        }

        public bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    string value = key.GetValue(RunValueName) as string;
                    return !string.IsNullOrEmpty(value) &&
                           string.Equals(value.Trim(), AutoStartCommand(), StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return false;
            }
        }

        public void ToggleAutoStart()
        {
            bool enable = !IsAutoStartEnabled();
            try
            {
                SetAutoStart(enable);
                if (autoStartItem != null)
                {
                    autoStartItem.Checked = enable;
                }

                ShowTrayTip(enable ? "已开启开机自动启动" : "已关闭开机自动启动", 1600);
            }
            catch (Exception ex)
            {
                MessageBox.Show("设置开机自启失败：" + ex.Message, "烟雨便签", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string AutoStartCommand()
        {
            return "\"" + Application.ExecutablePath + "\"";
        }

        private static void SetAutoStart(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (key == null)
                {
                    throw new InvalidOperationException("无法打开注册表启动项。");
                }

                if (enabled)
                {
                    key.SetValue(RunValueName, AutoStartCommand(), RegistryValueKind.String);
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (tray != null)
                {
                    tray.Visible = false;
                    tray.Dispose();
                }
                if (trayMenu != null)
                {
                    trayMenu.Dispose();
                }
            }

            base.Dispose(disposing);
        }
    }

    internal sealed class NoteForm : Form
    {
        private static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(255, 246, 169),
            Color.FromArgb(255, 221, 229),
            Color.FromArgb(216, 245, 196),
            Color.FromArgb(207, 232, 255),
            Color.FromArgb(231, 220, 255),
            Color.FromArgb(255, 228, 194)
        };

        private static readonly string[] BulletSymbols = new string[]
        {
            "•", "○", "▲", "△", "■", "□", "◆", "◇", "✓", "★", "-", "*", "→", "·", "☐"
        };

        private static readonly string[] HeaderLabels = new string[]
        {
            "列表", "颜色", "置顶", "最小化", "收起"
        };

        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCAPTION = 2;
        private const int CS_DROPSHADOW = 0x00020000;

        internal static readonly string WelcomeText =
            "欢迎使用烟雨便签\r\n\r\n直接在这里写，内容会自动保存。\r\n\r\n" +
            "· 拖动顶部移动，拖边缘缩放\r\n" +
            "· 右上角：列表 / 颜色 / 置顶 / 最小化 / 收起\r\n" +
            "· 再运行一次程序，或托盘右键「新建便签」，可以再开一张\r\n\r\n" +
            "把这段删掉，写你自己的吧。";

        private readonly float uiScale;
        private readonly int headerHeight;
        private readonly int edgeGrip;
        private readonly int buttonSize;
        private readonly int buttonGap;
        private readonly int headerRight;
        private readonly int cornerRadius;
        private readonly Font titleFont;
        private readonly Font statusFont;

        private readonly NoteAppContext app;
        private readonly string noteDir;
        private readonly string notePath;
        private readonly string statePath;

        private RichTextBox editor;
        private Font checkedFont;
        private Timer saveTimer;
        private Timer statusTimer;
        private ContextMenuStrip menu;
        private ToolStripMenuItem pinItem;
        private ToolStripMenuItem autoStartItem;
        private ContextMenuStrip bulletMenu;

        private int colorIndex;
        private float fontSize = 11.5f;
        private string activeBullet = "•";
        private Color ink = Color.Black;
        private Color headerColor = Color.Black;
        private Color headerInk = Color.Black;
        private bool headerDark;
        private string status = "";
        private int hover = -1;
        private int pressed = -1;
        private bool loading = true;
        private bool dirty;
        private bool closeForReal;
        private Rectangle[] headerRects;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public NoteForm(NoteAppContext app, string noteDir, Point? startAt)
        {
            this.app = app;
            this.noteDir = noteDir;
            notePath = Path.Combine(noteDir, "note.txt");
            statePath = Path.Combine(noteDir, "state.ini");

            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
            {
                uiScale = screen.DpiX / 96f;
            }

            headerHeight = S(40);
            edgeGrip = S(7);
            buttonSize = S(24);
            buttonGap = S(3);
            headerRight = S(10);
            cornerRadius = S(10);

            titleFont = PickFont(9f, FontStyle.Regular);
            statusFont = PickFont(8.5f, FontStyle.Regular);

            Text = "烟雨便签";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = true;
            KeyPreview = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            MinimumSize = new Size(S(250), S(180));
            ClientSize = new Size(S(340), S(380));
            BackColor = Palette[0];
            ApplyInk();

            Dictionary<string, string> state = ReadState();
            colorIndex = Clamp(ReadInt(state, "color", 0), 0, Palette.Length - 1);
            fontSize = Clamp(ReadFloat(state, "font", 11.5f), 8f, 24f);
            activeBullet = ReadString(state, "bullet", "•");
            if (!IsSupportedBullet(activeBullet))
            {
                activeBullet = "•";
            }
            BackColor = Palette[colorIndex];
            TopMost = ReadInt(state, "top", 0) != 0;
            ApplyInk();
            ApplySavedBounds(state, startAt);

            BuildEditor();
            BuildMenu();
            BuildBulletMenu();
            LayoutHeaderButtons();

            saveTimer = new Timer();
            saveTimer.Interval = 700;
            saveTimer.Tick += delegate
            {
                saveTimer.Stop();
                SaveAll(false);
            };

            statusTimer = new Timer();
            statusTimer.Interval = 1600;
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                status = "";
                Invalidate();
            };

            Icon = CreateAppIcon();
        }

        public string NoteDirectory
        {
            get { return noteDir; }
        }

        public int ScaleValue(int value)
        {
            return S(value);
        }

        public void ShowNote()
        {
            Show();
            if (WindowState != FormWindowState.Normal)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
            BringToFront();
            FocusEditor();
        }

        public void HideNote()
        {
            SaveAll(false);
            Hide();
            if (app != null)
            {
                app.NotifyHidden();
            }
        }

        public void CloseForGood()
        {
            closeForReal = true;
            Close();
        }

        public void FocusEditor()
        {
            if (editor != null)
            {
                editor.Focus();
            }
        }

        private int S(int value)
        {
            return (int)Math.Round(value * uiScale);
        }

        private float S(float value)
        {
            return value * uiScale;
        }

        private static T Clamp<T>(T value, T min, T max) where T : IComparable<T>
        {
            if (value.CompareTo(min) < 0) return min;
            if (value.CompareTo(max) > 0) return max;
            return value;
        }

        internal static Font PickFont(float size, FontStyle style)
        {
            string[] names = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" };
            for (int i = 0; i < names.Length; i++)
            {
                Font font = new Font(names[i], size, style);
                if (string.Equals(font.Name, names[i], StringComparison.OrdinalIgnoreCase))
                {
                    return font;
                }
                font.Dispose();
            }

            return new Font(FontFamily.GenericSansSerif, size, style);
        }

        private void ApplyInk()
        {
            ink = Color.FromArgb(
                (int)(BackColor.R * 0.30f),
                (int)(BackColor.G * 0.30f),
                (int)(BackColor.B * 0.30f));

            headerColor = ControlPaint.Dark(BackColor, 0.045f);
            float headerLum = (0.2126f * headerColor.R + 0.7152f * headerColor.G + 0.0722f * headerColor.B) / 255f;
            headerDark = headerLum < 0.55f;
            headerInk = headerDark ? Color.White : ink;

            if (editor != null)
            {
                editor.BackColor = BackColor;
                editor.ForeColor = ink;
                ApplyAllTodoStyles();
            }

            Invalidate();
        }

        private void ApplyTheme()
        {
            BackColor = Palette[colorIndex];
            ApplyInk();
        }

        private Dictionary<string, string> ReadState()
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(statePath))
                {
                    return result;
                }

                foreach (string line in File.ReadAllLines(statePath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        result[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        private static int ReadInt(Dictionary<string, string> state, string key, int fallback)
        {
            string raw;
            int value;
            if (state.TryGetValue(key, out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        private static float ReadFloat(Dictionary<string, string> state, string key, float fallback)
        {
            string raw;
            float value;
            if (state.TryGetValue(key, out raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        private static string ReadString(Dictionary<string, string> state, string key, string fallback)
        {
            string value;
            if (state.TryGetValue(key, out value))
            {
                return value;
            }
            return fallback;
        }

        private void ApplySavedBounds(Dictionary<string, string> state, Point? startAt)
        {
            int w = Math.Max(MinimumSize.Width, ReadInt(state, "w", ClientSize.Width));
            int h = Math.Max(MinimumSize.Height, ReadInt(state, "h", ClientSize.Height));
            int x = ReadInt(state, "x", int.MinValue);
            int y = ReadInt(state, "y", int.MinValue);

            bool onScreen = false;
            if (x != int.MinValue && y != int.MinValue)
            {
                Rectangle saved = new Rectangle(x, y, w, h);
                foreach (Screen screen in Screen.AllScreens)
                {
                    if (screen.WorkingArea.IntersectsWith(saved))
                    {
                        onScreen = true;
                        break;
                    }
                }
            }

            if (!onScreen)
            {
                if (startAt.HasValue)
                {
                    Rectangle area = Screen.FromPoint(startAt.Value).WorkingArea;
                    int minX = area.Left + S(8);
                    int minY = area.Top + S(8);
                    int maxX = Math.Max(minX, area.Right - w - S(8));
                    int maxY = Math.Max(minY, area.Bottom - h - S(8));
                    x = Math.Min(Math.Max(startAt.Value.X, minX), maxX);
                    y = Math.Min(Math.Max(startAt.Value.Y, minY), maxY);
                }
                else
                {
                    Rectangle area = Screen.PrimaryScreen.WorkingArea;
                    x = area.Left + (area.Width - w) / 2;
                    y = area.Top + (area.Height - h) / 2;
                }
            }

            Bounds = new Rectangle(x, y, w, h);
        }

        private void BuildEditor()
        {
            editor = new RichTextBox();
            editor.BorderStyle = BorderStyle.None;
            editor.ScrollBars = RichTextBoxScrollBars.Vertical;
            editor.WordWrap = true;
            editor.DetectUrls = false;
            editor.HideSelection = false;
            editor.BackColor = BackColor;
            editor.ForeColor = ink;
            editor.Font = PickFont(fontSize, FontStyle.Regular);
            editor.Dock = DockStyle.Fill;
            editor.Text = LoadNoteText();
            editor.TextChanged += delegate
            {
                if (!loading)
                {
                    dirty = true;
                    saveTimer.Stop();
                    saveTimer.Start();
                }
            };
            editor.MouseWheel += delegate(object sender, MouseEventArgs e)
            {
                if ((ModifierKeys & Keys.Control) == Keys.Control)
                {
                    ChangeFont(e.Delta > 0 ? 1f : -1f);
                }
            };
            editor.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
                {
                    if (HandleListEnter())
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                    }
                }
            };
            editor.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    ToggleTodoAt(e.Location);
                }
            };
            editor.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                editor.Cursor = IsOverTodoBox(e.Location) ? Cursors.Hand : Cursors.IBeam;
            };
            editor.MouseLeave += delegate { editor.Cursor = Cursors.IBeam; };

            Padding = new Padding(S(16), headerHeight + S(10), S(16), S(14));
            Controls.Add(editor);
        }

        private string LoadNoteText()
        {
            try
            {
                if (File.Exists(notePath))
                {
                    return File.ReadAllText(notePath, Encoding.UTF8);
                }
            }
            catch
            {
            }

            return WelcomeText;
        }

        private void BuildMenu()
        {
            menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.Font = PickFont(9.5f, FontStyle.Regular);

            menu.Items.Add("剪切", null, delegate { editor.Cut(); });
            menu.Items.Add("复制", null, delegate { editor.Copy(); });
            menu.Items.Add("粘贴", null, delegate { editor.Paste(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("换个颜色", null, delegate { NextColor(); });
            pinItem = new ToolStripMenuItem("窗口置顶");
            pinItem.Click += delegate { TogglePin(); };
            menu.Items.Add(pinItem);
            menu.Items.Add("字号大一点", null, delegate { ChangeFont(1f); });
            menu.Items.Add("字号小一点", null, delegate { ChangeFont(-1f); });
            autoStartItem = new ToolStripMenuItem("开机自动启动");
            autoStartItem.Click += delegate { app.ToggleAutoStart(); };
            menu.Items.Add(autoStartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("新建便签", null, delegate { app.CreateNote(this); });
            menu.Items.Add("清空便签", null, delegate { ClearNote(); });
            menu.Items.Add("删除这张便签", null, delegate { app.DeleteNote(this); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("隐藏这张便签", null, delegate { HideNote(); });
            menu.Items.Add("退出便签", null, delegate { app.ExitApp(); });
            menu.Opening += delegate
            {
                pinItem.Checked = TopMost;
                autoStartItem.Checked = app.IsAutoStartEnabled();
            };

            ContextMenuStrip = menu;
            editor.ContextMenuStrip = menu;
        }

        private void BuildBulletMenu()
        {
            bulletMenu = new ContextMenuStrip();
            bulletMenu.Font = PickFont(10f, FontStyle.Regular);

            AddBulletItem("•   实心圆", "•");
            AddBulletItem("○   空心圆", "○");
            AddBulletItem("1. 2. 3.   数字（自动递增）", "1.");
            AddBulletItem("☐   待办（空心方块，可打勾）", "☐");
            AddBulletItem("▲   实心三角形", "▲");
            AddBulletItem("△   空心三角形", "△");
            bulletMenu.Items.Add(new ToolStripSeparator());
            AddBulletItem("■   实心方块", "■");
            AddBulletItem("□   空心方块", "□");
            AddBulletItem("◆   实心菱形", "◆");
            AddBulletItem("◇   空心菱形", "◇");
            AddBulletItem("✓   对勾", "✓");
            AddBulletItem("★   星号", "★");
            AddBulletItem("-   短横线", "-");
            AddBulletItem("→   箭头", "→");
            bulletMenu.Items.Add(new ToolStripSeparator());
            AddBulletItem("无（关闭自动列表）", "");

            bulletMenu.Opening += delegate { UpdateBulletChecks(); };
            bulletMenu.Closed += delegate
            {
                if (editor != null)
                {
                    editor.Focus();
                }
            };
        }

        private void AddBulletItem(string label, string marker)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Tag = marker;
            item.Click += delegate { ApplyBullet(marker); };
            bulletMenu.Items.Add(item);
        }

        private void ShowBulletMenu()
        {
            if (bulletMenu == null)
            {
                return;
            }

            UpdateBulletChecks();
            Rectangle rect = GetButtonRect(0);
            bulletMenu.Show(this, new Point(rect.Left, headerHeight + S(2)));
        }

        private void UpdateBulletChecks()
        {
            string current = activeBullet;

            if (editor != null)
            {
                int lineStart = GetLogicalLineStart(editor.SelectionStart);
                int lineEnd = editor.Text.IndexOf('\n', lineStart);
                if (lineEnd < 0)
                {
                    lineEnd = editor.TextLength;
                }

                string line = editor.Text.Substring(lineStart, lineEnd - lineStart);
                if (line.EndsWith("\r"))
                {
                    line = line.Substring(0, line.Length - 1);
                }

                string indent;
                string style;
                string rest;
                int number;
                if (TryParseListLine(line, out indent, out style, out rest, out number))
                {
                    current = style;
                }
            }

            foreach (ToolStripItem entry in bulletMenu.Items)
            {
                ToolStripMenuItem item = entry as ToolStripMenuItem;
                if (item != null)
                {
                    item.Checked = string.Equals((string)item.Tag, current, StringComparison.Ordinal);
                }
            }
        }

        private void ApplyBullet(string marker)
        {
            if (editor == null)
            {
                return;
            }

            activeBullet = marker;
            SaveAll(false);

            int lineStart = GetLogicalLineStart(editor.SelectionStart);
            int lineEnd = editor.Text.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = editor.TextLength;
            }

            string line = editor.Text.Substring(lineStart, lineEnd - lineStart);
            if (line.EndsWith("\r"))
            {
                line = line.Substring(0, line.Length - 1);
            }

            string indent;
            string style;
            string rest;
            int number;
            bool hasMarker = TryParseListLine(line, out indent, out style, out rest, out number);

            if (marker.Length == 0)
            {
                if (hasMarker)
                {
                    int markerStart = lineStart + indent.Length;
                    int markerLength = line.Length - indent.Length - rest.Length;
                    if (markerLength > 0)
                    {
                        int caret = editor.SelectionStart;
                        editor.Select(markerStart, markerLength);
                        editor.SelectedText = "";
                        editor.SelectionStart = caret > markerStart
                            ? Math.Max(markerStart, caret - markerLength)
                            : markerStart;
                    }
                }
                ApplyAllTodoStyles();
                return;
            }

            string prefix;
            string newLine;

            if (marker == "1.")
            {
                if (hasMarker && style == "1.")
                {
                    prefix = indent + number.ToString(CultureInfo.InvariantCulture) + ". ";
                    newLine = prefix + rest;
                }
                else
                {
                    prefix = indent + "1. ";
                    newLine = prefix + (hasMarker ? rest : line.Substring(indent.Length));
                }
            }
            else
            {
                prefix = indent + marker + " ";
                newLine = prefix + (hasMarker ? rest : line.Substring(indent.Length));
            }

            if (newLine != line)
            {
                int caret = editor.SelectionStart;
                editor.Select(lineStart, line.Length);
                editor.SelectedText = newLine;

                int delta = newLine.Length - line.Length;
                if (caret <= lineStart)
                {
                    editor.SelectionStart = lineStart + prefix.Length;
                }
                else
                {
                    editor.SelectionStart = caret + delta;
                }
            }

            ApplyAllTodoStyles();
        }

        private bool HandleListEnter()
        {
            if (editor == null || editor.SelectionLength > 0 || string.IsNullOrEmpty(activeBullet))
            {
                return false;
            }

            int caret = editor.SelectionStart;
            int lineStart = GetLogicalLineStart(editor.SelectionStart);
            int lineEnd = editor.Text.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = editor.TextLength;
            }

            string line = editor.Text.Substring(lineStart, lineEnd - lineStart);
            if (line.EndsWith("\r"))
            {
                line = line.Substring(0, line.Length - 1);
            }

            string indent;
            string style;
            string rest;
            int number;
            if (!TryParseListLine(line, out indent, out style, out rest, out number))
            {
                return false;
            }

            if (rest.Trim().Length == 0)
            {
                editor.Select(lineStart + indent.Length, line.Length - indent.Length);
                editor.SelectedText = "";
                editor.SelectionStart = lineStart + indent.Length;
                ApplyAllTodoStyles();
                return true;
            }

            string nextMarker = style == "1."
                ? (number + 1).ToString(CultureInfo.InvariantCulture) + ". "
                : style + " ";

            string insert = "\n" + indent + nextMarker;
            editor.SelectedText = insert;
            editor.SelectionStart = caret + insert.Length;
            ApplyAllTodoStyles();
            return true;
        }

        private static bool TryParseListLine(string line, out string indent, out string style, out string rest, out int number)
        {
            indent = "";
            style = "";
            rest = "";
            number = 0;

            int i = 0;
            while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
            {
                i++;
            }

            indent = line.Substring(0, i);
            string body = line.Substring(i);

            int digits = 0;
            while (digits < body.Length && char.IsDigit(body[digits]))
            {
                digits++;
            }

            if (digits > 0 && digits + 1 < body.Length && body[digits] == '.' && body[digits + 1] == ' ')
            {
                int parsed;
                if (int.TryParse(body.Substring(0, digits), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                {
                    style = "1.";
                    number = parsed;
                    rest = body.Substring(digits + 2);
                    return true;
                }
            }

            if (body.StartsWith("☐ ", StringComparison.Ordinal))
            {
                style = "☐";
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith("☑ ", StringComparison.Ordinal))
            {
                style = "☐";
                rest = body.Substring(2);
                return true;
            }

            for (int s = 0; s < BulletSymbols.Length; s++)
            {
                string symbol = BulletSymbols[s];
                if (body.StartsWith(symbol + " ", StringComparison.Ordinal))
                {
                    style = symbol;
                    rest = body.Substring(symbol.Length + 1);
                    return true;
                }
            }

            return false;
        }

        private static bool IsSupportedBullet(string marker)
        {
            if (marker.Length == 0 || marker == "1.")
            {
                return true;
            }

            for (int i = 0; i < BulletSymbols.Length; i++)
            {
                if (string.Equals(BulletSymbols[i], marker, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private int GetLogicalLineStart(int index)
        {
            string text = editor.Text;
            if (index <= 0)
            {
                return 0;
            }
            if (index > text.Length)
            {
                index = text.Length;
            }

            int pos = text.LastIndexOf('\n', index - 1);
            return pos + 1;
        }

        private static bool TryParseTodoLine(string line, out string indent, out bool isChecked, out string rest)
        {
            indent = "";
            isChecked = false;
            rest = "";

            int i = 0;
            while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
            {
                i++;
            }

            indent = line.Substring(0, i);
            string body = line.Substring(i);

            if (body.StartsWith("☐ ", StringComparison.Ordinal))
            {
                isChecked = false;
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith("☑ ", StringComparison.Ordinal))
            {
                isChecked = true;
                rest = body.Substring(2);
                return true;
            }

            return false;
        }

        private bool GetTodoAt(Point location, out int lineStart, out int lineLength, out int boxPos, out bool isChecked)
        {
            lineStart = -1;
            lineLength = 0;
            boxPos = -1;
            isChecked = false;

            if (editor == null)
            {
                return false;
            }

            int index = editor.GetCharIndexFromPosition(location);
            int start = GetLogicalLineStart(index);
            string text = editor.Text;
            int end = text.IndexOf('\n', start);
            if (end < 0)
            {
                end = text.Length;
            }

            string line = text.Substring(start, end - start);
            if (line.EndsWith("\r"))
            {
                line = line.Substring(0, line.Length - 1);
            }

            string indent;
            bool checkedState;
            string rest;
            if (!TryParseTodoLine(line, out indent, out checkedState, out rest))
            {
                return false;
            }

            int box = start + indent.Length;
            if (index < box || index > box + 1)
            {
                return false;
            }

            lineStart = start;
            lineLength = end - start;
            boxPos = box;
            isChecked = checkedState;
            return true;
        }

        private bool IsOverTodoBox(Point location)
        {
            int lineStart;
            int lineLength;
            int boxPos;
            bool isChecked;
            return GetTodoAt(location, out lineStart, out lineLength, out boxPos, out isChecked);
        }

        private void ToggleTodoAt(Point location)
        {
            int lineStart;
            int lineLength;
            int boxPos;
            bool isChecked;
            if (!GetTodoAt(location, out lineStart, out lineLength, out boxPos, out isChecked))
            {
                return;
            }

            editor.Select(boxPos, 1);
            editor.SelectedText = isChecked ? "☐" : "☑";
            ApplyAllTodoStyles();
            editor.SelectionStart = boxPos + 1;
            editor.SelectionLength = 0;
            editor.Focus();
        }

        private void ApplyAllTodoStyles()
        {
            if (editor == null)
            {
                return;
            }

            RefreshCheckedFont();

            int selStart = editor.SelectionStart;
            int selLength = editor.SelectionLength;

            editor.SuspendLayout();
            try
            {
                if (editor.TextLength > 0)
                {
                    editor.SelectAll();
                    editor.SelectionFont = editor.Font;
                    editor.SelectionColor = ink;
                }

                string text = editor.Text;
                int pos = 0;
                while (pos < text.Length)
                {
                    int nl = text.IndexOf('\n', pos);
                    int end = nl < 0 ? text.Length : nl;
                    string line = text.Substring(pos, end - pos);
                    if (line.EndsWith("\r"))
                    {
                        line = line.Substring(0, line.Length - 1);
                    }

                    string indent;
                    bool isChecked;
                    string rest;
                    if (TryParseTodoLine(line, out indent, out isChecked, out rest) && isChecked)
                    {
                        int styleStart = pos + indent.Length + 2;
                        if (styleStart < end)
                        {
                            editor.Select(styleStart, end - styleStart);
                            editor.SelectionFont = checkedFont;
                            editor.SelectionColor = GetCheckedColor();
                        }
                    }

                    pos = nl < 0 ? text.Length : nl + 1;
                }

                int start = Math.Min(selStart, editor.TextLength);
                int length = Math.Min(selLength, editor.TextLength - start);
                editor.Select(start, length);
            }
            finally
            {
                editor.ResumeLayout();
            }
        }

        private void RefreshCheckedFont()
        {
            if (editor == null)
            {
                return;
            }

            if (checkedFont == null ||
                checkedFont.Size != editor.Font.Size ||
                !string.Equals(checkedFont.FontFamily.Name, editor.Font.FontFamily.Name, StringComparison.Ordinal))
            {
                if (checkedFont != null)
                {
                    checkedFont.Dispose();
                }
                checkedFont = new Font(editor.Font, FontStyle.Strikeout);
            }
        }

        private Color GetCheckedColor()
        {
            return Blend(ink, BackColor, 0.45f);
        }

        private static Color Blend(Color from, Color to, float amount)
        {
            return Color.FromArgb(
                (int)Math.Round(from.R + (to.R - from.R) * amount),
                (int)Math.Round(from.G + (to.G - from.G) * amount),
                (int)Math.Round(from.B + (to.B - from.B) * amount));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            loading = false;

            if (editor != null)
            {
                editor.SelectionStart = editor.TextLength;
                editor.SelectionLength = 0;
                ApplyAllTodoStyles();
                editor.ClearUndo();
                editor.SelectionStart = editor.TextLength;
                editor.SelectionLength = 0;
                editor.Focus();
            }

            Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel)
            {
                return;
            }

            if (!closeForReal && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                BeginInvoke(new MethodInvoker(HideNote));
                return;
            }

            if (saveTimer != null)
            {
                saveTimer.Stop();
            }
            SaveAll(true);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (checkedFont != null)
            {
                checkedFont.Dispose();
                checkedFont = null;
            }

            base.OnFormClosed(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            LayoutHeaderButtons();

            if (WindowState == FormWindowState.Normal)
            {
                ApplyRegion();
            }

            if (!loading && saveTimer != null && WindowState == FormWindowState.Normal)
            {
                saveTimer.Stop();
                saveTimer.Start();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRegion();
        }

        private void ApplyRegion()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }

            using (GraphicsPath path = RoundRect(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), cornerRadius))
            {
                System.Drawing.Region old = Region;
                Region = new Region(path);
                if (old != null)
                {
                    old.Dispose();
                }
            }
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);

            if (!loading && saveTimer != null && WindowState == FormWindowState.Normal)
            {
                saveTimer.Stop();
                saveTimer.Start();
            }
        }

        private void SaveAll(bool force)
        {
            try
            {
                Directory.CreateDirectory(noteDir);

                bool wroteText = dirty || force;
                if (wroteText)
                {
                    File.WriteAllText(notePath, editor.Text, new UTF8Encoding(false));
                    dirty = false;
                }

                Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("x=" + bounds.X);
                sb.AppendLine("y=" + bounds.Y);
                sb.AppendLine("w=" + bounds.Width);
                sb.AppendLine("h=" + bounds.Height);
                sb.AppendLine("color=" + colorIndex);
                sb.AppendLine("top=" + (TopMost ? 1 : 0));
                sb.AppendLine("font=" + fontSize.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("bullet=" + activeBullet);
                File.WriteAllText(statePath, sb.ToString(), Encoding.UTF8);

                if (wroteText)
                {
                    ShowStatus("已保存");
                }
            }
            catch
            {
                ShowStatus("保存失败");
            }
        }

        private void ShowStatus(string text)
        {
            status = text;
            if (statusTimer != null)
            {
                statusTimer.Stop();
                statusTimer.Start();
            }
            Invalidate();
        }

        private void NextColor()
        {
            colorIndex = (colorIndex + 1) % Palette.Length;
            ApplyTheme();
            SaveAll(false);
        }

        private void TogglePin()
        {
            TopMost = !TopMost;
            LayoutHeaderButtons();
            Invalidate();
            SaveAll(false);
        }

        private void ChangeFont(float delta)
        {
            float next = Clamp(fontSize + delta, 8f, 24f);
            if (Math.Abs(next - fontSize) < 0.01f)
            {
                return;
            }

            fontSize = next;
            editor.Font = PickFont(fontSize, FontStyle.Regular);
            ApplyAllTodoStyles();
            SaveAll(false);
        }

        private void ClearNote()
        {
            if (MessageBox.Show(this, "确定清空这张便签吗？", "烟雨便签", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            editor.Clear();
            dirty = true;
            SaveAll(false);
        }

        private void LayoutHeaderButtons()
        {
            if (ClientSize.Width <= 0 || titleFont == null)
            {
                return;
            }

            Rectangle[] rects = new Rectangle[HeaderLabels.Length];
            int right = ClientSize.Width - headerRight;
            int y = (headerHeight - buttonSize) / 2;

            for (int i = HeaderLabels.Length - 1; i >= 0; i--)
            {
                string label = GetHeaderLabel(i);
                Size textSize = TextRenderer.MeasureText(
                    label, titleFont, Size.Empty, TextFormatFlags.NoPadding);
                int w = Math.Max(buttonSize, textSize.Width + S(5));
                rects[i] = new Rectangle(right - w, y, w, buttonSize);
                right = rects[i].Left - buttonGap;
            }

            headerRects = rects;
        }

        private string GetHeaderLabel(int index)
        {
            return index == 2 && TopMost ? "已置顶" : HeaderLabels[index];
        }

        private Rectangle GetButtonRect(int index)
        {
            if (headerRects == null)
            {
                LayoutHeaderButtons();
            }

            return headerRects[index];
        }

        private int HitButton(Point point)
        {
            for (int i = 0; i < 5; i++)
            {
                if (GetButtonRect(i).Contains(point))
                {
                    return i;
                }
            }
            return -1;
        }

        private void PressButton(int index)
        {
            switch (index)
            {
                case 0:
                    ShowBulletMenu();
                    break;
                case 1:
                    NextColor();
                    break;
                case 2:
                    TogglePin();
                    break;
                case 3:
                    WindowState = FormWindowState.Minimized;
                    break;
                case 4:
                    Close();
                    break;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int hit = HitButton(e.Location);
            if (hit != hover)
            {
                hover = hit;
                Invalidate();
            }

            if (hit >= 0)
            {
                Cursor = Cursors.Hand;
            }
            else if (e.Y < headerHeight)
            {
                Cursor = Cursors.SizeAll;
            }
            else
            {
                Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = -1;
            pressed = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            int hit = HitButton(e.Location);
            if (hit >= 0)
            {
                pressed = hit;
                Invalidate();
            }
            else if (e.Y < headerHeight)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            int hit = HitButton(e.Location);
            if (pressed >= 0 && hit == pressed)
            {
                PressButton(pressed);
            }

            pressed = -1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush background = new SolidBrush(BackColor))
            {
                g.FillRectangle(background, ClientRectangle);
            }

            using (SolidBrush header = new SolidBrush(headerColor))
            {
                g.FillRectangle(header, 0, 0, ClientSize.Width, headerHeight);
            }

            using (Pen divider = new Pen(Color.FromArgb(26, 0, 0, 0)))
            {
                g.DrawLine(divider, 0, headerHeight - 1, ClientSize.Width, headerHeight - 1);
            }

            string label = "";
            float labelAvailable = GetButtonRect(0).Left - S(8);
            if (status.Length > 0)
            {
                if (S(8) + g.MeasureString(status, titleFont).Width <= labelAvailable)
                {
                    label = status;
                }
            }
            else
            {
                CultureInfo zh = CultureInfo.GetCultureInfo("zh-CN");
                DateTime today = DateTime.Now;
                string[] dateCandidates = new string[]
                {
                    today.ToString("M月d日 ddd", zh),
                    today.ToString("M月d日", zh),
                    today.ToString("M/d", CultureInfo.InvariantCulture)
                };

                foreach (string candidate in dateCandidates)
                {
                    if (S(8) + g.MeasureString(candidate, titleFont).Width <= labelAvailable)
                    {
                        label = candidate;
                        break;
                    }
                }
            }

            if (label.Length > 0)
            {
                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(headerDark ? 210 : 140, headerInk)))
                {
                    float textY = (headerHeight - titleFont.GetHeight(g)) / 2f;
                    g.DrawString(label, titleFont, textBrush, S(8), textY);
                }
            }

            for (int i = 0; i < 5; i++)
            {
                DrawButton(g, i, GetButtonRect(i));
            }
        }

        private void DrawButton(Graphics g, int index, Rectangle rect)
        {
            bool hot = hover == index;
            bool down = pressed == index;
            bool pinned = index == 2 && TopMost;

            if (pinned)
            {
                using (GraphicsPath path = RoundRect(rect, S(6)))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, 59, 130, 246)))
                {
                    g.FillPath(brush, path);
                }

                if (headerDark)
                {
                    using (GraphicsPath path = RoundRect(rect, S(6)))
                    using (Pen pen = new Pen(Color.FromArgb(90, 255, 255, 255), 1f))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            if (hot || down)
            {
                Color fill = pinned
                    ? Color.FromArgb(down ? 50 : 28, 255, 255, 255)
                    : (headerDark
                        ? Color.FromArgb(down ? 46 : 24, 255, 255, 255)
                        : Color.FromArgb(down ? 32 : 18, 0, 0, 0));

                using (GraphicsPath path = RoundRect(rect, S(6)))
                using (SolidBrush brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
            }

            Color fg = pinned ? Color.White : Color.FromArgb(175, headerInk);

            TextRenderer.DrawText(
                g,
                GetHeaderLabel(index),
                titleFont,
                rect,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NoteAppContext.WmAppNewNote)
            {
                if (app != null)
                {
                    app.CreateNote(this);
                }
                return;
            }

            if (m.Msg == WM_NCHITTEST)
            {
                int packed = m.LParam.ToInt32();
                int screenX = (short)(packed & 0xFFFF);
                int screenY = (short)((packed >> 16) & 0xFFFF);
                Point p = PointToClient(new Point(screenX, screenY));

                bool left = p.X >= 0 && p.X <= edgeGrip;
                bool right = p.X <= ClientSize.Width && p.X >= ClientSize.Width - edgeGrip;
                bool top = p.Y >= 0 && p.Y <= edgeGrip;
                bool bottom = p.Y <= ClientSize.Height && p.Y >= ClientSize.Height - edgeGrip;

                IntPtr hit = IntPtr.Zero;
                if (top && left) hit = (IntPtr)13;
                else if (top && right) hit = (IntPtr)14;
                else if (bottom && left) hit = (IntPtr)16;
                else if (bottom && right) hit = (IntPtr)17;
                else if (left) hit = (IntPtr)10;
                else if (right) hit = (IntPtr)11;
                else if (top) hit = (IntPtr)12;
                else if (bottom) hit = (IntPtr)15;

                if (hit != IntPtr.Zero)
                {
                    m.Result = hit;
                    return;
                }
            }

            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S))
            {
                SaveAll(true);
                return true;
            }

            if (keyData == (Keys.Control | Keys.N))
            {
                app.CreateNote(this);
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static GraphicsPath RoundRect(Rectangle rect, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static Icon CreateAppIcon()
        {
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null)
                {
                    return extracted;
                }
            }
            catch
            {
            }

            return (Icon)SystemIcons.Application.Clone();
        }
    }
}
