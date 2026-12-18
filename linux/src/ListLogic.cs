using System;
using System.Collections.Generic;
using System.Globalization;

namespace SimpleSticky
{
    /// <summary>
    /// 项目符号 / 待办行的纯文本解析逻辑。
    /// 与 Windows 版 StickyNote.cs 中的同名方法保持完全一致的语义。
    /// </summary>
    internal static class ListLogic
    {
        internal static readonly string[] BulletSymbols = new string[]
        {
            "•", "○", "▲", "△", "■", "□", "◆", "◇", "✓", "★", "-", "*", "→", "·", "☐", "◯"
        };

        /// <summary>方框待办：未勾选 / 已勾选。</summary>
        internal const string SquareUnchecked = "☐";
        internal const string SquareChecked = "☑";

        /// <summary>圆圈待办：未勾选 / 已勾选。</summary>
        internal const string CircleUnchecked = "◯";
        internal const string CircleChecked = "◉";

        internal static bool TryParseListLine(string line, out string indent, out string style, out string rest, out int number)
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
            if (body.StartsWith("◯ ", StringComparison.Ordinal))
            {
                style = "◯";
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith("◉ ", StringComparison.Ordinal))
            {
                style = "◯";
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

        internal static bool IsSupportedBullet(string marker)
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

        internal static bool TryParseTodoLine(string line, out string indent, out bool isChecked, out string rest, out bool isCircle)
        {
            indent = "";
            isChecked = false;
            rest = "";
            isCircle = false;

            int i = 0;
            while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
            {
                i++;
            }

            indent = line.Substring(0, i);
            string body = line.Substring(i);

            if (body.StartsWith(SquareUnchecked + " ", StringComparison.Ordinal))
            {
                isChecked = false;
                isCircle = false;
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith(SquareChecked + " ", StringComparison.Ordinal))
            {
                isChecked = true;
                isCircle = false;
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith(CircleUnchecked + " ", StringComparison.Ordinal))
            {
                isChecked = false;
                isCircle = true;
                rest = body.Substring(2);
                return true;
            }
            if (body.StartsWith(CircleChecked + " ", StringComparison.Ordinal))
            {
                isChecked = true;
                isCircle = true;
                rest = body.Substring(2);
                return true;
            }

            return false;
        }

        /// <summary>按待办种类取「勾选后 / 取消勾选后」应写入的字符。</summary>
        internal static string ToggleMarker(bool isCircle, bool isChecked)
        {
            if (isCircle)
            {
                return isChecked ? CircleUnchecked : CircleChecked;
            }
            return isChecked ? SquareUnchecked : SquareChecked;
        }

        internal static int GetLogicalLineStart(string text, int index)
        {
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

        /// <summary>取逻辑行内容（去掉行尾的 \r）。</summary>
        internal static string GetLineText(string text, int lineStart, out int lineEnd)
        {
            int end = text.IndexOf('\n', lineStart);
            if (end < 0)
            {
                end = text.Length;
            }

            lineEnd = end;
            string line = text.Substring(lineStart, end - lineStart);
            if (line.EndsWith("\r"))
            {
                line = line.Substring(0, line.Length - 1);
            }
            return line;
        }
    }
}
