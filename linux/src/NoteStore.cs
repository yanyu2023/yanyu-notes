using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SimpleSticky
{
    /// <summary>
    /// 便签数据读写。文件格式与 Windows 版完全一致：
    /// 每张便签一个文件夹，内含 note.txt（UTF-8 无 BOM 纯文本）和 state.ini（键=值）。
    /// </summary>
    internal static class NoteStore
    {
        internal static string ResolveDataDir()
        {
            string custom = Environment.GetEnvironmentVariable("STICKY_DATA");
            if (!string.IsNullOrEmpty(custom))
            {
                return custom;
            }

            string configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrEmpty(configHome))
            {
                configHome = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".config");
            }

            return Path.Combine(configHome, "SimpleStickyNote");
        }

        internal static Dictionary<string, string> ReadState(string statePath)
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

        internal static int ReadInt(Dictionary<string, string> state, string key, int fallback)
        {
            string raw;
            int value;
            if (state.TryGetValue(key, out raw) &&
                int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        internal static float ReadFloat(Dictionary<string, string> state, string key, float fallback)
        {
            string raw;
            float value;
            if (state.TryGetValue(key, out raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }
            return fallback;
        }

        internal static string ReadString(Dictionary<string, string> state, string key, string fallback)
        {
            string value;
            if (state.TryGetValue(key, out value))
            {
                return value;
            }
            return fallback;
        }

        internal static void WriteNoteText(string notePath, string text)
        {
            // 与 Windows 版保持一致：CRLF 换行，UTF-8 无 BOM。
            string normalized = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(notePath, normalized, new UTF8Encoding(false));
        }

        internal static string ReadNoteText(string notePath)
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
            return null;
        }

        internal static void WriteState(string statePath, int x, int y, int w, int h,
            int color, bool top, float font, string bullet)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("x=" + x.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("y=" + y.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("w=" + w.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("h=" + h.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("color=" + color.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("top=" + (top ? 1 : 0));
            sb.AppendLine("font=" + font.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("bullet=" + bullet);
            File.WriteAllText(statePath, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>把旧版本的单张便签迁移到 notes\note-0001。</summary>
        internal static void MigrateLegacyNote(string dataDir, string notesDir)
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

        internal static string NewNoteDir(string notesDir)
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
    }
}
