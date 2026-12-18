using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;

namespace SimpleSticky
{
    /// <summary>
    /// 一张便签窗口。对应 Windows 版的 NoteForm。
    /// </summary>
    internal sealed class NoteWindow : Window
    {
        internal static readonly Color[] Palette = new Color[]
        {
            Color.FromRgb(255, 246, 169),
            Color.FromRgb(255, 221, 229),
            Color.FromRgb(216, 245, 196),
            Color.FromRgb(207, 232, 255),
            Color.FromRgb(231, 220, 255),
            Color.FromRgb(255, 228, 194)
        };

        internal static readonly string WelcomeText =
            "欢迎使用烟雨便签\r\n\r\n直接在这里写，内容会自动保存。\r\n\r\n" +
            "· 拖动顶部移动，拖边缘缩放\r\n" +
            "· 右上角：列表 / 颜色 / 置顶 / 最小化 / 收起\r\n" +
            "· 再运行一次程序，或托盘右键「新建便签」，可以再开一张\r\n\r\n" +
            "把这段删掉，写你自己的吧。";

        private const double HeaderHeight = NoteHeader.HeaderHeight;
        private const double EdgeGrip = 7;
        private const double NoteCornerRadius = 10;
        private const double ShadowMargin = 10;
        private const double DefaultWidth = 340;
        private const double DefaultHeight = 380;
        private const double MinContentWidth = 250;
        private const double MinContentHeight = 180;

        internal static readonly FontFamily UiFont =
            new FontFamily("Noto Sans CJK SC, Noto Sans Symbols2, DejaVu Sans, Microsoft YaHei UI, Microsoft YaHei, WenQuanYi Micro Hei, Sans");

        private static double PtToPx(double pt)
        {
            return pt * 96.0 / 72.0;
        }

        private readonly NoteApp app;
        private readonly string noteDir;
        private readonly string notePath;
        private readonly string statePath;

        private Border root;
        private Grid layout;
        private NoteHeader header;
        private TextEditor editor;
        private DispatcherTimer saveTimer;
        private DispatcherTimer statusTimer;
        private MenuFlyout menu;
        private MenuItem pinItem;
        private MenuItem autoStartItem;
        private MenuFlyout bulletMenu;
        private readonly List<MenuItem> bulletItems = new List<MenuItem>();

        private int colorIndex;
        private float fontSize = 11.5f;
        private string activeBullet = "•";
        private Color backColor;
        private Color ink;
        private Color headerColor;
        private Color headerInk;
        private bool headerDark;
        private string status = "";
        private bool loading = true;
        private bool dirty;
        private bool closeForReal;
        private bool suppressEnterLogic;
        private readonly List<int> pendingNewlines = new List<int>();
        private bool newlinePostScheduled;
        private bool shadowApplied = true;

        internal IBrush CheckedBrush { get; private set; }

        internal IBrush InkBrush { get; private set; }

        public NoteWindow(NoteApp app, string noteDir, PixelPoint? startAt)
        {
            this.app = app;
            this.noteDir = noteDir;
            notePath = Path.Combine(noteDir, "note.txt");
            statePath = Path.Combine(noteDir, "state.ini");

            Title = "烟雨便签";
            SystemDecorations = SystemDecorations.None;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
            Background = Brushes.Transparent;
            CanResize = true;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            MinWidth = MinContentWidth + ShadowMargin * 2;
            MinHeight = MinContentHeight + ShadowMargin * 2;

            Dictionary<string, string> state = NoteStore.ReadState(statePath);
            colorIndex = Clamp(NoteStore.ReadInt(state, "color", 0), 0, Palette.Length - 1);
            fontSize = Clamp(NoteStore.ReadFloat(state, "font", 11.5f), 8f, 24f);
            activeBullet = NoteStore.ReadString(state, "bullet", "•");
            if (!ListLogic.IsSupportedBullet(activeBullet))
            {
                activeBullet = "•";
            }

            backColor = Palette[colorIndex];
            Topmost = NoteStore.ReadInt(state, "top", 0) != 0;
            ApplyInk();

            ApplySavedBounds(state, startAt);

            BuildVisuals();
            BuildMenu();
            BuildBulletMenu();

            saveTimer = new DispatcherTimer();
            saveTimer.Interval = TimeSpan.FromMilliseconds(700);
            saveTimer.Tick += delegate
            {
                saveTimer.Stop();
                SaveAll(false);
            };

            statusTimer = new DispatcherTimer();
            statusTimer.Interval = TimeSpan.FromMilliseconds(1600);
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                status = "";
                RefreshHeaderLabel();
                header.InvalidateVisual();
            };

            Icon = NoteApp.AppIcon;
            RefreshHeaderLabel();
        }

        internal string NoteDirectory
        {
            get { return noteDir; }
        }

        internal double ScaleValue(double value)
        {
            return value;
        }

        private static T Clamp<T>(T value, T min, T max) where T : IComparable<T>
        {
            if (value.CompareTo(min) < 0) return min;
            if (value.CompareTo(max) > 0) return max;
            return value;
        }

        // ---------- 外观 ----------

        private static (double h, double l, double s) RgbToHls(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double l = (max + min) / 2.0;
            double h = 0, s = 0;

            if (max != min)
            {
                double d = max - min;
                s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
                if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
                else if (max == g) h = (b - r) / d + 2;
                else h = (r - g) / d + 4;
                h /= 6.0;
            }

            return (h, l, s);
        }

        private static Color HlsToRgb(double h, double l, double s)
        {
            if (s == 0)
            {
                byte v = (byte)Math.Round(l * 255);
                return Color.FromRgb(v, v, v);
            }

            Func<double, double, double, double> hue2rgb = (p, q, t) =>
            {
                if (t < 0) t += 1;
                if (t > 1) t -= 1;
                if (t < 1.0 / 6.0) return p + (q - p) * 6 * t;
                if (t < 1.0 / 2.0) return q;
                if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6;
                return p;
            };

            double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            double p = 2 * l - q;
            double r = hue2rgb(p, q, h + 1.0 / 3.0);
            double g = hue2rgb(p, q, h);
            double b = hue2rgb(p, q, h - 1.0 / 3.0);

            return Color.FromRgb(
                (byte)Math.Round(r * 255),
                (byte)Math.Round(g * 255),
                (byte)Math.Round(b * 255));
        }

        private static Color Darken(Color color, float ratio)
        {
            var hls = RgbToHls(color);
            return HlsToRgb(hls.h, hls.l * (1.0 - ratio), hls.s);
        }

        private static Color Blend(Color from, Color to, float amount)
        {
            return Color.FromRgb(
                (byte)Math.Round(from.R + (to.R - from.R) * amount),
                (byte)Math.Round(from.G + (to.G - from.G) * amount),
                (byte)Math.Round(from.B + (to.B - from.B) * amount));
        }

        private void ApplyInk()
        {
            ink = Color.FromRgb(
                (byte)(backColor.R * 0.30f),
                (byte)(backColor.G * 0.30f),
                (byte)(backColor.B * 0.30f));

            headerColor = Darken(backColor, 0.045f);
            float headerLum = (0.2126f * headerColor.R + 0.7152f * headerColor.G + 0.0722f * headerColor.B) / 255f;
            headerDark = headerLum < 0.55f;
            headerInk = headerDark ? Colors.White : ink;

            CheckedBrush = new SolidColorBrush(Blend(ink, backColor, 0.45f));
            InkBrush = new SolidColorBrush(ink);

            if (root != null)
            {
                root.Background = new SolidColorBrush(backColor);
            }

            if (header != null)
            {
                header.HeaderColor = headerColor;
                header.HeaderInk = headerInk;
                header.HeaderDark = headerDark;
                header.InvalidateVisual();
            }

            if (editor != null)
            {
                editor.Foreground = new SolidColorBrush(ink);
                editor.TextArea.TextView.Redraw();
            }
        }

        private void ApplyTheme()
        {
            backColor = Palette[colorIndex];
            ApplyInk();
        }

        private void RefreshHeaderLabel()
        {
            if (header == null)
            {
                return;
            }

            List<string> candidates = new List<string>();
            if (status.Length > 0)
            {
                candidates.Add(status);
            }
            else
            {
                CultureInfo zh = CultureInfo.GetCultureInfo("zh-CN");
                DateTime today = DateTime.Now;
                candidates.Add(today.ToString("M月d日 ddd", zh));
                candidates.Add(today.ToString("M月d日", zh));
                candidates.Add(today.ToString("M/d", CultureInfo.InvariantCulture));
            }

            header.LabelCandidates = candidates;
        }

        // ---------- 位置与尺寸 ----------

        private static bool Intersects(PixelRect a, PixelRect b)
        {
            return a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
        }

        private void ApplySavedBounds(Dictionary<string, string> state, PixelPoint? startAt)
        {
            double w = Math.Max(MinContentWidth, NoteStore.ReadInt(state, "w", (int)DefaultWidth));
            double h = Math.Max(MinContentHeight, NoteStore.ReadInt(state, "h", (int)DefaultHeight));
            int x = NoteStore.ReadInt(state, "x", int.MinValue);
            int y = NoteStore.ReadInt(state, "y", int.MinValue);

            double winW = w + ShadowMargin * 2;
            double winH = h + ShadowMargin * 2;

            double scaling = Screens.Primary != null && Screens.Primary.Scaling > 0
                ? Screens.Primary.Scaling
                : 1.0;
            int winWpx = (int)Math.Round(winW * scaling);
            int winHpx = (int)Math.Round(winH * scaling);

            bool onScreen = false;
            if (x != int.MinValue && y != int.MinValue)
            {
                PixelRect saved = new PixelRect(x, y, winWpx, winHpx);
                foreach (Screen screen in Screens.All)
                {
                    if (Intersects(screen.WorkingArea, saved))
                    {
                        onScreen = true;
                        break;
                    }
                }
            }

            if (!onScreen)
            {
                int margin = (int)Math.Round(8 * scaling);

                if (startAt.HasValue)
                {
                    Screen screen = Screens.ScreenFromPoint(startAt.Value);
                    PixelRect area = screen != null ? screen.WorkingArea : Screens.Primary.WorkingArea;
                    int minX = area.X + margin;
                    int minY = area.Y + margin;
                    int maxX = Math.Max(minX, area.Right - winWpx - margin);
                    int maxY = Math.Max(minY, area.Bottom - winHpx - margin);
                    x = Math.Min(Math.Max(startAt.Value.X, minX), maxX);
                    y = Math.Min(Math.Max(startAt.Value.Y, minY), maxY);
                }
                else
                {
                    PixelRect area = Screens.Primary.WorkingArea;
                    x = area.X + (area.Width - winWpx) / 2;
                    y = area.Y + (area.Height - winHpx) / 2;
                }
            }

            Width = winW;
            Height = winH;
            Position = new PixelPoint(x, y);
        }

        // ---------- 控件搭建 ----------

        private void BuildVisuals()
        {
            root = new Border
            {
                CornerRadius = new CornerRadius(NoteCornerRadius),
                ClipToBounds = true,
                Background = new SolidColorBrush(backColor),
                Margin = new Thickness(ShadowMargin),
                BoxShadow = new BoxShadows(new BoxShadow
                {
                    OffsetX = 0,
                    OffsetY = 3,
                    Blur = 12,
                    Spread = 0,
                    Color = Color.FromArgb(70, 0, 0, 0)
                })
            };

            layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            layout.RowDefinitions.Add(new RowDefinition(new GridLength(1, GridUnitType.Star)));

            header = new NoteHeader(new Typeface(UiFont), PtToPx(9));
            header.HeaderColor = headerColor;
            header.HeaderInk = headerInk;
            header.HeaderDark = headerDark;
            header.Pinned = Topmost;
            header.ButtonClicked += PressButton;
            header.DragRequested += e => BeginMoveDrag(e);
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            editor = new TextEditor
            {
                ShowLineNumbers = false,
                WordWrap = true,
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(ink),
                BorderThickness = new Thickness(0),
                FontFamily = UiFont,
                FontSize = PtToPx(fontSize),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(16, 10, 16, 14)
            };
            editor.Options.HighlightCurrentLine = false;
            editor.Options.AllowScrollBelowDocument = false;
            Grid.SetRow(editor, 1);
            layout.Children.Add(editor);

            root.Child = layout;
            Content = root;

            // 边缘缩放：隧道事件，优先于子控件
            root.AddHandler(PointerPressedEvent, OnRootPointerPressed, RoutingStrategies.Tunnel);
            root.AddHandler(PointerMovedEvent, OnRootPointerMoved, RoutingStrategies.Tunnel);

            // 快捷键与滚轮
            AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
            editor.AddHandler(PointerWheelChangedEvent, OnEditorWheel, RoutingStrategies.Tunnel);
            editor.TextArea.AddHandler(PointerPressedEvent, OnEditorPointerPressed,
                RoutingStrategies.Bubble, true);
            editor.Document.TextChanged += OnEditorTextChanged;
            editor.Document.Changed += OnDocumentChanged;

            editor.Text = LoadNoteText();
        }

        private string LoadNoteText()
        {
            string text = NoteStore.ReadNoteText(notePath);
            return text ?? WelcomeText;
        }

        private void BuildMenu()
        {
            menu = new MenuFlyout();

            MenuItem cut = NewItem("剪切", 9.5);
            cut.Click += delegate { editor.Cut(); };
            menu.Items.Add(cut);

            MenuItem copy = NewItem("复制", 9.5);
            copy.Click += delegate { editor.Copy(); };
            menu.Items.Add(copy);

            MenuItem paste = NewItem("粘贴", 9.5);
            paste.Click += delegate { editor.Paste(); };
            menu.Items.Add(paste);

            menu.Items.Add(new Separator());

            MenuItem color = NewItem("换个颜色", 9.5);
            color.Click += delegate { NextColor(); };
            menu.Items.Add(color);

            pinItem = NewItem("窗口置顶", 9.5);
            pinItem.ToggleType = MenuItemToggleType.CheckBox;
            pinItem.Click += delegate { TogglePin(); };
            menu.Items.Add(pinItem);

            MenuItem bigger = NewItem("字号大一点", 9.5);
            bigger.Click += delegate { ChangeFont(1f); };
            menu.Items.Add(bigger);

            MenuItem smaller = NewItem("字号小一点", 9.5);
            smaller.Click += delegate { ChangeFont(-1f); };
            menu.Items.Add(smaller);

            autoStartItem = NewItem("开机自动启动", 9.5);
            autoStartItem.ToggleType = MenuItemToggleType.CheckBox;
            autoStartItem.Click += delegate { app.ToggleAutoStart(); };
            menu.Items.Add(autoStartItem);

            menu.Items.Add(new Separator());

            MenuItem newNote = NewItem("新建便签", 9.5);
            newNote.Click += delegate { app.CreateNote(this); };
            menu.Items.Add(newNote);

            MenuItem clear = NewItem("清空便签", 9.5);
            clear.Click += delegate { ClearNote(); };
            menu.Items.Add(clear);

            MenuItem delete = NewItem("删除这张便签", 9.5);
            delete.Click += delegate { app.DeleteNote(this); };
            menu.Items.Add(delete);

            menu.Items.Add(new Separator());

            MenuItem hide = NewItem("隐藏这张便签", 9.5);
            hide.Click += delegate { HideNote(); };
            menu.Items.Add(hide);

            MenuItem exit = NewItem("退出便签", 9.5);
            exit.Click += delegate { app.ExitApp(); };
            menu.Items.Add(exit);

            menu.Opening += delegate
            {
                pinItem.IsChecked = Topmost;
                autoStartItem.IsChecked = app.IsAutoStartEnabled();
            };

            root.ContextFlyout = menu;
            editor.ContextFlyout = menu;
        }

        private static MenuItem NewItem(string header, double sizePt)
        {
            return new MenuItem
            {
                Header = header,
                FontFamily = UiFont,
                FontSize = PtToPx(sizePt)
            };
        }

        private void BuildBulletMenu()
        {
            bulletMenu = new MenuFlyout();

            AddBulletItem("•   实心圆", "•");
            AddBulletItem("○   空心圆", "○");
            AddBulletItem("1. 2. 3.   数字（自动递增）", "1.");
            AddTodoBulletItem("待办（方框，可打勾）", ListLogic.SquareUnchecked, false);
            AddTodoBulletItem("待办（圆圈，可打勾）", ListLogic.CircleUnchecked, true);
            AddBulletItem("▲   实心三角形", "▲");
            AddBulletItem("△   空心三角形", "△");
            bulletMenu.Items.Add(new Separator());
            AddBulletItem("■   实心方块", "■");
            AddBulletItem("□   空心方块", "□");
            AddBulletItem("◆   实心菱形", "◆");
            AddBulletItem("◇   空心菱形", "◇");
            AddBulletItem("✓   对勾", "✓");
            AddBulletItem("★   星号", "★");
            AddBulletItem("-   短横线", "-");
            AddBulletItem("→   箭头", "→");
            bulletMenu.Items.Add(new Separator());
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
            MenuItem item = NewItem(label, 10);
            item.Tag = marker;
            item.ToggleType = MenuItemToggleType.CheckBox;
            item.Click += delegate { ApplyBullet(marker); };
            bulletMenu.Items.Add(item);
            bulletItems.Add(item);
        }

        /// <summary>待办类菜单项：标记用矢量绘制，不依赖字体里有没有 ☐ ◯ 这些字符。</summary>
        private void AddTodoBulletItem(string label, string marker, bool isCircle)
        {
            MenuItem item = new MenuItem
            {
                FontFamily = UiFont,
                FontSize = PtToPx(10),
                ToggleType = MenuItemToggleType.CheckBox,
                Tag = marker
            };

            StackPanel panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center
            };

            panel.Children.Add(new MarkerPreview(isCircle, false, new SolidColorBrush(Color.FromRgb(51, 51, 51))));
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = PtToPx(10),
                VerticalAlignment = VerticalAlignment.Center
            });

            item.Header = panel;
            item.Click += delegate { ApplyBullet(marker); };
            bulletMenu.Items.Add(item);
            bulletItems.Add(item);
        }

        private void ShowBulletMenu()
        {
            UpdateBulletChecks();
            Rect rect = header.GetButtonRect(0);
            bulletMenu.Placement = PlacementMode.BottomEdgeAlignedLeft;
            bulletMenu.HorizontalOffset = rect.Left;
            bulletMenu.VerticalOffset = 0;
            bulletMenu.ShowAt(header, false);
        }

        private void UpdateBulletChecks()
        {
            string current = activeBullet;

            string text = editor.Text;
            int lineStart = ListLogic.GetLogicalLineStart(text, editor.CaretOffset);
            int lineEnd;
            string line = ListLogic.GetLineText(text, lineStart, out lineEnd);

            string indent;
            string style;
            string rest;
            int number;
            if (ListLogic.TryParseListLine(line, out indent, out style, out rest, out number))
            {
                current = style;
            }

            foreach (MenuItem item in bulletItems)
            {
                item.IsChecked = string.Equals((string)item.Tag, current, StringComparison.Ordinal);
            }
        }

        // ---------- 项目符号 ----------

        private void ApplyBullet(string marker)
        {
            activeBullet = marker;
            SaveAll(false);

            string text = editor.Text;
            int lineStart = ListLogic.GetLogicalLineStart(text, editor.CaretOffset);
            int lineEnd;
            string line = ListLogic.GetLineText(text, lineStart, out lineEnd);

            string indent;
            string style;
            string rest;
            int number;
            bool hasMarker = ListLogic.TryParseListLine(line, out indent, out style, out rest, out number);

            if (marker.Length == 0)
            {
                if (hasMarker)
                {
                    int markerStart = lineStart + indent.Length;
                    int markerLength = line.Length - indent.Length - rest.Length;
                    if (markerLength > 0)
                    {
                        int caret = editor.CaretOffset;
                        ReplaceText(markerStart, markerLength, "");
                        editor.CaretOffset = caret > markerStart
                            ? Math.Max(markerStart, caret - markerLength)
                            : markerStart;
                    }
                }
                RedrawEditor();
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
                int caret = editor.CaretOffset;
                ReplaceText(lineStart, line.Length, newLine);

                int delta = newLine.Length - line.Length;
                editor.CaretOffset = caret <= lineStart ? lineStart + prefix.Length : caret + delta;
            }

            RedrawEditor();
        }

        /// <summary>用户按下回车后（换行已经插入），在这里补上列表续行 / 结束列表。</summary>
        private void HandleListEnterAfterNewline(int newlinePos)
        {
            if (string.IsNullOrEmpty(activeBullet) || editor.SelectionLength > 0)
            {
                return;
            }

            string text = editor.Text;
            int lineStart = ListLogic.GetLogicalLineStart(text, newlinePos);
            int lineEnd;
            string line = ListLogic.GetLineText(text, lineStart, out lineEnd);
            if (lineEnd != newlinePos)
            {
                return;
            }

            string indent;
            string style;
            string rest;
            int number;
            if (!ListLogic.TryParseListLine(line, out indent, out style, out rest, out number))
            {
                return;
            }

            suppressEnterLogic = true;
            try
            {
                if (rest.Trim().Length == 0)
                {
                    // 空项目：去掉符号，并且不换行
                    int removeStart = lineStart + indent.Length;
                    int removeLength = (newlinePos + 1) - removeStart;
                    ReplaceText(removeStart, removeLength, "");
                    editor.CaretOffset = removeStart;
                }
                else
                {
                    string nextMarker = style == "1."
                        ? (number + 1).ToString(CultureInfo.InvariantCulture) + ". "
                        : style + " ";
                    string insert = indent + nextMarker;
                    ReplaceText(newlinePos + 1, 0, insert);
                    editor.CaretOffset = newlinePos + 1 + insert.Length;
                }
            }
            finally
            {
                suppressEnterLogic = false;
            }

            RedrawEditor();
        }

        private void ReplaceText(int offset, int length, string text)
        {
            bool previous = suppressEnterLogic;
            suppressEnterLogic = true;
            try
            {
                editor.Document.Replace(offset, length, text);
            }
            finally
            {
                suppressEnterLogic = previous;
            }
        }

        private void RedrawEditor()
        {
            if (editor != null && editor.TextArea != null && editor.TextArea.TextView != null)
            {
                editor.TextArea.TextView.Redraw();
            }
        }

        private void OnEditorTextChanged(object sender, EventArgs e)
        {
            if (loading)
            {
                return;
            }

            dirty = true;
            saveTimer.Stop();
            saveTimer.Start();
        }

        /// <summary>
        /// 用编辑控件给出的精确变更信息判断「刚刚插入了一个换行」。
        /// 不能用前后文本求公共前缀的方式：在行尾回车时，插入的 \n 与原有的 \n 相同，
        /// 前缀会越过去，导致取到下一行行首（空行），列表续行就失效了。
        ///
        /// 注意：不能在变更事件里直接改文档（会崩），所以这里只记录偏移，
        /// 交给下一帧统一处理。
        /// </summary>
        private void OnDocumentChanged(object sender, DocumentChangeEventArgs e)
        {
            if (loading || suppressEnterLogic)
            {
                return;
            }

            if (e.RemovalLength != 0)
            {
                return;
            }

            // 文档是 LF 时插入 "\n"，是 CRLF 时插入 "\r\n"，两种都要认
            if (e.InsertionLength != 1 && e.InsertionLength != 2)
            {
                return;
            }

            if (e.Offset < 0 || e.Offset + e.InsertionLength > editor.Document.TextLength)
            {
                return;
            }

            string inserted = editor.Document.GetText(e.Offset, e.InsertionLength);

            int newlinePos;
            if (inserted == "\n")
            {
                newlinePos = e.Offset;
            }
            else if (inserted == "\r\n")
            {
                newlinePos = e.Offset + 1;
            }
            else
            {
                return;
            }

            pendingNewlines.Add(newlinePos);

            if (!newlinePostScheduled)
            {
                newlinePostScheduled = true;
                Dispatcher.UIThread.Post(ProcessPendingNewlines);
            }
        }

        private void ProcessPendingNewlines()
        {
            newlinePostScheduled = false;

            if (loading)
            {
                pendingNewlines.Clear();
                return;
            }

            while (pendingNewlines.Count > 0)
            {
                int pos = pendingNewlines[0];
                pendingNewlines.RemoveAt(0);

                if (pos < 0 || pos >= editor.Document.TextLength || editor.Document.GetCharAt(pos) != '\n')
                {
                    continue;
                }

                int before = editor.Document.TextLength;
                HandleListEnterAfterNewline(pos);
                int delta = editor.Document.TextLength - before;

                // 本次处理会改动文档，后面排队的偏移要跟着修正
                if (delta != 0)
                {
                    for (int i = 0; i < pendingNewlines.Count; i++)
                    {
                        if (pendingNewlines[i] > pos)
                        {
                            pendingNewlines[i] += delta;
                        }
                    }
                }
            }
        }


        // ---------- 待办 ----------

        private void OnEditorPointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(editor).Properties.IsLeftButtonPressed)
            {
                return;
            }

            // 等编辑控件自己把光标移到点击位置后再判断是否点中了待办方块。
            Dispatcher.UIThread.Post(ToggleTodoAtCaret);
        }

        private void ToggleTodoAtCaret()
        {
            if (editor.SelectionLength > 0)
            {
                return;
            }

            string text = editor.Text;
            int index = editor.CaretOffset;
            int start = ListLogic.GetLogicalLineStart(text, index);
            int lineEnd;
            string line = ListLogic.GetLineText(text, start, out lineEnd);

            string indent;
            bool isChecked;
            string rest;
            bool isCircle;
            if (!ListLogic.TryParseTodoLine(line, out indent, out isChecked, out rest, out isCircle))
            {
                return;
            }

            int box = start + indent.Length;
            if (index < box || index > box + 1)
            {
                return;
            }

            ReplaceText(box, 1, ListLogic.ToggleMarker(isCircle, isChecked));
            editor.CaretOffset = box + 1;
            RedrawEditor();
        }

        // ---------- 输入 ----------

        private void OnEditorWheel(object sender, PointerWheelEventArgs e)
        {
            if ((e.KeyModifiers & KeyModifiers.Control) == KeyModifiers.Control)
            {
                ChangeFont(e.Delta.Y > 0 ? 1f : -1f);
                e.Handled = true;
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if ((e.KeyModifiers & KeyModifiers.Control) == KeyModifiers.Control)
            {
                if (e.Key == Key.S)
                {
                    SaveAll(true);
                    e.Handled = true;
                    return;
                }

                if (e.Key == Key.N)
                {
                    app.CreateNote(this);
                    e.Handled = true;
                    return;
                }
            }
        }

        private WindowEdge HitEdge(Point p)
        {
            Size size = root.Bounds.Size;
            bool left = p.X >= 0 && p.X <= EdgeGrip;
            bool right = p.X <= size.Width && p.X >= size.Width - EdgeGrip;
            bool top = p.Y >= 0 && p.Y <= EdgeGrip;
            bool bottom = p.Y <= size.Height && p.Y >= size.Height - EdgeGrip;

            if (top && left) return WindowEdge.NorthWest;
            if (top && right) return WindowEdge.NorthEast;
            if (bottom && left) return WindowEdge.SouthWest;
            if (bottom && right) return WindowEdge.SouthEast;
            if (left) return WindowEdge.West;
            if (right) return WindowEdge.East;
            if (top) return WindowEdge.North;
            if (bottom) return WindowEdge.South;
            return (WindowEdge)(-1);
        }

        private void OnRootPointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(root).Properties.IsLeftButtonPressed)
            {
                return;
            }

            WindowEdge edge = HitEdge(e.GetPosition(root));
            if ((int)edge >= 0)
            {
                BeginResizeDrag(edge, e);
                e.Handled = true;
            }
        }

        private void OnRootPointerMoved(object sender, PointerEventArgs e)
        {
            WindowEdge edge = HitEdge(e.GetPosition(root));
            if ((int)edge < 0)
            {
                return;
            }

            switch (edge)
            {
                case WindowEdge.North:
                case WindowEdge.South:
                    root.Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
                    break;
                case WindowEdge.East:
                case WindowEdge.West:
                    root.Cursor = new Cursor(StandardCursorType.SizeWestEast);
                    break;
                case WindowEdge.NorthWest:
                case WindowEdge.SouthEast:
                    root.Cursor = new Cursor(StandardCursorType.TopLeftCorner);
                    break;
                default:
                    root.Cursor = new Cursor(StandardCursorType.TopRightCorner);
                    break;
            }
        }

        // ---------- 行为 ----------

        internal void ShowNote()
        {
            if (!IsVisible)
            {
                Show();
            }

            if (WindowState != WindowState.Normal)
            {
                WindowState = WindowState.Normal;
            }

            Activate();
            FocusEditor();
        }

        internal void HideNote()
        {
            SaveAll(false);
            Hide();
            if (app != null)
            {
                app.NotifyHidden();
            }
        }

        internal void CloseForGood()
        {
            closeForReal = true;
            Close();
        }

        internal void FocusEditor()
        {
            if (editor != null)
            {
                editor.Focus();
            }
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
                    WindowState = WindowState.Minimized;
                    break;
                case 4:
                    Close();
                    break;
            }
        }

        private void NextColor()
        {
            colorIndex = (colorIndex + 1) % Palette.Length;
            ApplyTheme();
            SaveAll(false);
        }

        private void TogglePin()
        {
            Topmost = !Topmost;
            if (header != null)
            {
                header.Pinned = Topmost;
                header.InvalidateVisual();
            }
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
            editor.FontSize = PtToPx(fontSize);
            RedrawEditor();
            SaveAll(false);
        }

        private async void ClearNote()
        {
            bool ok = await Dialogs.Confirm(this, "确定清空这张便签吗？", "烟雨便签");
            if (!ok)
            {
                return;
            }

            editor.Text = "";
            dirty = true;
            SaveAll(false);
        }

        private void SaveAll(bool force)
        {
            try
            {
                Directory.CreateDirectory(noteDir);

                bool wroteText = dirty || force;
                if (wroteText)
                {
                    NoteStore.WriteNoteText(notePath, editor.Text);
                    dirty = false;
                }

                int margin = shadowApplied ? (int)ShadowMargin : 0;
                double contentW = Math.Max(MinContentWidth, Bounds.Width - margin * 2);
                double contentH = Math.Max(MinContentHeight, Bounds.Height - margin * 2);

                NoteStore.WriteState(
                    statePath,
                    Position.X + margin,
                    Position.Y + margin,
                    (int)Math.Round(contentW),
                    (int)Math.Round(contentH),
                    colorIndex,
                    Topmost,
                    fontSize,
                    activeBullet);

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
            RefreshHeaderLabel();
            if (header != null)
            {
                header.InvalidateVisual();
            }
        }

        // ---------- 生命周期 ----------

        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);

            ApplyTransparencyFallback();

            if (editor.TextArea != null && editor.TextArea.TextView != null)
            {
                editor.TextArea.TextView.LineTransformers.Add(new TodoColorizer(this));
                editor.TextArea.TextView.BackgroundRenderers.Add(new TodoMarkerRenderer(this));
            }

            loading = false;

            editor.CaretOffset = editor.Text.Length;
            editor.Select(editor.CaretOffset, 0);
            editor.Document.UndoStack.ClearAll();
            editor.Focus();
            RedrawEditor();
        }

        /// <summary>合成器不支持透明时，去掉圆角与阴影，避免出现黑边。</summary>
        private void ApplyTransparencyFallback()
        {
            if (!shadowApplied)
            {
                return;
            }

            if (ActualTransparencyLevel == WindowTransparencyLevel.Transparent)
            {
                return;
            }

            shadowApplied = false;
            root.Margin = new Thickness(0);
            root.CornerRadius = new CornerRadius(0);
            root.BoxShadow = default;

            double scale = RenderScaling > 0 ? RenderScaling : 1.0;
            int shift = (int)Math.Round(ShadowMargin * scale);
            Position = new PixelPoint(Position.X + shift, Position.Y + shift);
            Width = Math.Max(MinContentWidth, Width - ShadowMargin * 2);
            Height = Math.Max(MinContentHeight, Height - ShadowMargin * 2);
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            if (!closeForReal &&
                e.CloseReason != WindowCloseReason.OSShutdown)
            {
                e.Cancel = true;
                HideNote();
                return;
            }

            if (saveTimer != null)
            {
                saveTimer.Stop();
            }
            SaveAll(true);

            base.OnClosing(e);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == Window.WindowStateProperty && WindowState == WindowState.Normal)
            {
                RedrawEditor();
            }
        }
    }
}
