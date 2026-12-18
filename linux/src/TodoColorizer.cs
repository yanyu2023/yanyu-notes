using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace SimpleSticky
{
    /// <summary>
    /// 处理待办行的文字样式：
    /// 1) 把行首的标记字符（☐ ☑ ◯ ◉）隐藏成透明，由 TodoMarkerRenderer 画矢量图形；
    /// 2) 已勾选的行，文字加删除线并变浅。
    /// 对应 Windows 版 RichTextBox 的 ApplyAllTodoStyles。
    /// </summary>
    internal sealed class TodoColorizer : DocumentColorizingTransformer
    {
        private readonly NoteWindow owner;

        internal TodoColorizer(NoteWindow owner)
        {
            this.owner = owner;
        }

        protected override void ColorizeLine(DocumentLine line)
        {
            if (line.Length <= 0 || CurrentContext == null)
            {
                return;
            }

            string text = CurrentContext.Document.GetText(line.Offset, line.Length);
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
                return;
            }

            int markerStart = line.Offset + indent.Length;
            int markerEnd = markerStart + 1;
            int styleStart = markerStart + 2;
            int styleEnd = line.Offset + text.Length;

            if (markerEnd > line.Offset + text.Length)
            {
                return;
            }

            // 隐藏标记字符本身
            ChangeLinePart(markerStart, markerEnd, e =>
            {
                e.TextRunProperties.SetForegroundBrush(Brushes.Transparent);
            });

            if (isChecked && styleStart < styleEnd)
            {
                ChangeLinePart(styleStart, styleEnd, e =>
                {
                    e.TextRunProperties.SetForegroundBrush(owner.CheckedBrush);
                    e.TextRunProperties.SetTextDecorations(TextDecorations.Strikethrough);
                });
            }
        }
    }
}
