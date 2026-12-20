using System;
using System.Collections.Generic;
using System.IO;

namespace FM27MediaMod
{
    internal static class DialogueLocale
    {
        static readonly Dictionary<(int, string), string> Lines = new();
        static readonly Dictionary<int, List<VoiceCore.Entry>> Forms = new();
        static readonly Dictionary<IntPtr, (int Id, string English, string Display)> Seen = new();

        internal static void Load(string dir)
        {
            Lines.Clear();
            Forms.Clear();
            Reset();
            var path = Path.Combine(dir, "zh-CN.tsv");
            if (!File.Exists(path)) return;
            foreach (var line in File.ReadLines(path))
            {
                var p = line.Split('\t');
                if (p.Length < 2 || p.Length > 3 || !int.TryParse(p[0], out var id)) continue;
                string key = p.Length == 2 ? "base" : p[1];
                string text = p[p.Length - 1];
                if (text.Length > 0) Lines.Add((id, key), text);
            }
            var bases = Path.Combine(dir, "zh-bases.tsv");
            if (!File.Exists(bases)) return;
            foreach (var line in File.ReadLines(bases))
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0 || !int.TryParse(line.Substring(0, tab), out var id)) continue;
                var text = line.Substring(tab + 1);
                if (VoiceCore.E.TryGetValue(id, out var e) && e.Base == text) continue;
                if (!Forms.TryGetValue(id, out var forms)) Forms[id] = forms = new();
                forms.Add(VoiceCore.Template(text));
            }
        }

        internal static bool NativeActive => Lines.Count != 0;

        // The game expands the base, not the selected variant. Never parse the rewritten sentence.
        internal static string Render(int id, string key, string source, string english)
        {
            if (!Lines.TryGetValue((id, key), out var text)) return english;
            if (!text.Contains("[%")) return text;
            var vals = VoiceCore.Values(id, source, out _);
            if (vals == null && Forms.TryGetValue(id, out var forms))
                foreach (var form in forms)
                    if ((vals = VoiceCore.Values(form, source, out _)) != null) break;
            if (vals == null) return english;
            var result = VoiceCore.Apply(text, vals);
            return string.IsNullOrEmpty(result) || result.Contains("[%") ? english : result;
        }

        internal static string Bind(IntPtr ptr, int id, string english, string display)
        {
            if (id >= 0) Seen[ptr] = (id, english, display);
            else Seen.Remove(ptr);
            return display;
        }

        internal static string Original(IntPtr ptr, string shown, out int id)
        {
            if (Seen.TryGetValue(ptr, out var entry) && shown == entry.Display)
            {
                id = entry.Id;
                return entry.English;
            }
            id = -1;
            return shown;
        }

        internal static void Reset() => Seen.Clear();
    }
}
