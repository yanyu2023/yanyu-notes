using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace SimpleSticky
{
    /// <summary>
    /// 便签顶部的自绘标题栏：左侧日期/保存状态，右侧五个文字按钮。
    /// 外观与 Windows 版 NoteForm.OnPaint 完全对应。
    /// </summary>
    internal sealed class NoteHeader : Control
    {
        internal const double HeaderHeight = 40;
        internal const double ButtonSize = 24;
        internal const double ButtonGap = 3;
        internal const double HeaderRight = 10;
        private const double ButtonRadius = 6;
        private const double LabelLeft = 8;

        internal static readonly string[] Labels = new string[]
        {
            "列表", "颜色", "置顶", "最小化", "收起"
        };

        private readonly Typeface typeface;
        private readonly double emSize;

        private Rect[] rects = new Rect[0];
        private int hover = -1;
        private int pressed = -1;

        internal Color HeaderColor { get; set; }
        internal Color HeaderInk { get; set; }
        internal bool HeaderDark { get; set; }
        internal bool Pinned { get; set; }

        /// <summary>左侧要显示的候选文本，按顺序取第一个放得下的。</summary>
        internal IList<string> LabelCandidates { get; set; } = new List<string>();

        internal event Action<int> ButtonClicked;
        internal event Action<PointerPressedEventArgs> DragRequested;

        internal NoteHeader(Typeface typeface, double emSize)
        {
            this.typeface = typeface;
            this.emSize = emSize;
            this.Height = HeaderHeight;
            this.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
        }

        internal Rect GetButtonRect(int index)
        {
            LayoutButtons();
            return rects[index];
        }

        private string GetLabel(int index)
        {
            return index == 2 && Pinned ? "已置顶" : Labels[index];
        }

        private FormattedText MakeText(string text, IBrush brush)
        {
            return new FormattedText(
                text ?? string.Empty,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                emSize,
                brush);
        }

        private void LayoutButtons()
        {
            double width = Bounds.Width;
            if (width <= 0)
            {
                return;
            }

            Rect[] result = new Rect[Labels.Length];
            double right = width - HeaderRight;
            double y = (HeaderHeight - ButtonSize) / 2;

            for (int i = Labels.Length - 1; i >= 0; i--)
            {
                FormattedText measured = MakeText(GetLabel(i), Brushes.Black);
                double w = Math.Max(ButtonSize, measured.Width + 5);
                result[i] = new Rect(right - w, y, w, ButtonSize);
                right = result[i].Left - ButtonGap;
            }

            rects = result;
        }

        private int HitButton(Point point)
        {
            if (rects.Length == 0)
            {
                LayoutButtons();
            }

            for (int i = 0; i < rects.Length; i++)
            {
                if (rects[i].Contains(point))
                {
                    return i;
                }
            }
            return -1;
        }

        public override void Render(DrawingContext context)
        {
            LayoutButtons();

            Size size = Bounds.Size;
            if (size.Width <= 0)
            {
                return;
            }

            context.FillRectangle(
                new SolidColorBrush(HeaderColor),
                new Rect(0, 0, size.Width, HeaderHeight));

            context.DrawLine(
                new Pen(new SolidColorBrush(Color.FromArgb(26, 0, 0, 0)), 1),
                new Point(0, HeaderHeight - 1),
                new Point(size.Width, HeaderHeight - 1));

            // 左侧标签：保存状态或日期
            double available = rects.Length > 0 ? rects[0].Left - LabelLeft : size.Width;
            string label = null;
            if (LabelCandidates != null)
            {
                foreach (string candidate in LabelCandidates)
                {
                    if (string.IsNullOrEmpty(candidate))
                    {
                        continue;
                    }

                    FormattedText probe = MakeText(candidate, Brushes.Black);
                    if (LabelLeft + probe.Width <= available)
                    {
                        label = candidate;
                        break;
                    }
                }
            }

            if (label != null)
            {
                IBrush brush = new SolidColorBrush(
                    Color.FromArgb(HeaderDark ? (byte)210 : (byte)140, HeaderInk.R, HeaderInk.G, HeaderInk.B));
                FormattedText text = MakeText(label, brush);
                double textY = (HeaderHeight - text.Height) / 2;
                context.DrawText(text, new Point(LabelLeft, textY));
            }

            for (int i = 0; i < rects.Length; i++)
            {
                DrawButton(context, i, rects[i]);
            }
        }

        private void DrawButton(DrawingContext context, int index, Rect rect)
        {
            bool hot = hover == index;
            bool down = pressed == index;
            bool pinned = index == 2 && Pinned;

            RoundedRect rounded = new RoundedRect(rect, ButtonRadius, ButtonRadius);

            if (pinned)
            {
                context.DrawRectangle(
                    new SolidColorBrush(Color.FromArgb(235, 59, 130, 246)),
                    null,
                    rounded);

                if (HeaderDark)
                {
                    context.DrawRectangle(
                        null,
                        new Pen(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), 1),
                        rounded);
                }
            }

            if (hot || down)
            {
                Color fill = pinned
                    ? Color.FromArgb(down ? (byte)50 : (byte)28, 255, 255, 255)
                    : (HeaderDark
                        ? Color.FromArgb(down ? (byte)46 : (byte)24, 255, 255, 255)
                        : Color.FromArgb(down ? (byte)32 : (byte)18, 0, 0, 0));

                context.DrawRectangle(new SolidColorBrush(fill), null, rounded);
            }

            Color fg = pinned
                ? Colors.White
                : Color.FromArgb(175, HeaderInk.R, HeaderInk.G, HeaderInk.B);

            FormattedText text = MakeText(GetLabel(index), new SolidColorBrush(fg));
            double x = rect.Left + (rect.Width - text.Width) / 2;
            double y = rect.Top + (rect.Height - text.Height) / 2;
            context.DrawText(text, new Point(x, y));
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);

            int hit = HitButton(e.GetPosition(this));
            if (hit != hover)
            {
                hover = hit;
                InvalidateVisual();
            }

            Cursor = hit >= 0
                ? new Cursor(StandardCursorType.Hand)
                : new Cursor(StandardCursorType.SizeAll);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            hover = -1;
            pressed = -1;
            InvalidateVisual();
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);

            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                return;
            }

            int hit = HitButton(e.GetPosition(this));
            if (hit >= 0)
            {
                pressed = hit;
                InvalidateVisual();
            }
            else
            {
                DragRequested?.Invoke(e);
            }

            e.Handled = true;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);

            int hit = HitButton(e.GetPosition(this));
            if (pressed >= 0 && hit == pressed)
            {
                ButtonClicked?.Invoke(pressed);
            }

            pressed = -1;
            InvalidateVisual();
            e.Handled = true;
        }
    }
}
