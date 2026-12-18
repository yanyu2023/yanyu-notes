using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace SimpleSticky
{
    /// <summary>
    /// 在编辑区里把待办行的行首标记画成矢量方框 / 圆圈（勾选后带对勾）。
    /// 文档里的字符本身仍然保留（☐ ☑ ◯ ◉），只是用 TodoColorizer 把它隐藏了，
    /// 所以数据文件格式和 Windows 版完全兼容。
    /// </summary>
    internal sealed class TodoMarkerRenderer : IBackgroundRenderer
    {
        private readonly NoteWindow owner;

        internal TodoMarkerRenderer(NoteWindow owner)
        {
            this.owner = owner;
        }

        public KnownLayer Layer
        {
            get { return KnownLayer.Text; }
        }

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (textView == null || textView.Document == null || textView.VisualLines == null)
            {
                return;
            }

            IBrush brush = owner.InkBrush;
            if (brush == null)
            {
                return;
            }

            HashSet<int> drawn = new HashSet<int>();

            foreach (VisualLine visualLine in textView.VisualLines)
            {
                DocumentLine documentLine = visualLine.FirstDocumentLine;
                if (documentLine == null || documentLine.Length <= 0)
                {
                    continue;
                }

                string text = textView.Document.GetText(documentLine.Offset, documentLine.Length);
                if (text.EndsWith("\r"))
                {
                    text = text.Substring(0, text.Length - 1);
                }

                string indent;
                bool isChecked;
                string rest;
                bool isCircle;
                if (!ListLogic.TryParseTodoLine(text, out indent, out isChecked, out rest, out isCircle))
                {
                    continue;
                }

                int offset = documentLine.Offset + indent.Length;
                if (offset + 1 > textView.Document.TextLength || !drawn.Add(offset))
                {
                    continue;
                }

                Point top = textView.GetVisualPosition(
                    new TextViewPosition(textView.Document.GetLocation(offset)), VisualYPosition.TextTop);
                Point bottom = textView.GetVisualPosition(
                    new TextViewPosition(textView.Document.GetLocation(offset)), VisualYPosition.TextBottom);
                Point next = textView.GetVisualPosition(
                    new TextViewPosition(textView.Document.GetLocation(offset + 1)), VisualYPosition.TextTop);

                double cellWidth = Math.Max(1.0, next.X - top.X);
                double cellHeight = Math.Max(1.0, bottom.Y - top.Y);
                double side = Math.Min(cellHeight * 0.80, cellWidth * 0.92);
                if (side < 4)
                {
                    continue;
                }

                double centerX = top.X + cellWidth / 2;
                double centerY = (top.Y + bottom.Y) / 2;
                Rect box = new Rect(centerX - side / 2, centerY - side / 2, side, side);

                MarkerPainter.Draw(drawingContext, box, isCircle, isChecked, brush, Math.Max(1.2, side * 0.10));
            }
        }
    }
}
